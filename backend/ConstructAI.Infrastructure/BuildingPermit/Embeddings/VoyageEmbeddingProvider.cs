using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConstructAI.Application.BuildingPermit.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Infrastructure.BuildingPermit.Embeddings;

/// <summary>
/// Anropar Voyage AI Embeddings API (https://api.voyageai.com/v1/embeddings)
/// för semantiska embeddings optimerade för juridiska texter och svenska.
///
/// Särdrag:
/// - Skiljer på input_type "document" (indexering) och "query" (sökning)
/// - Stöder batch-anrop upp till MaxBatchSize texter per request
/// - Exponentiell backoff vid HTTP 429 och 5xx
/// - Validerar vektordimensioner mot konfigurerat värde
/// - Loggar input_count, input_type, latency_ms och tokens_used per batch
/// </summary>
public sealed class VoyageEmbeddingProvider : IEmbeddingProvider
{
    private const string EmbeddingsPath = "v1/embeddings";

    private readonly IHttpClientFactory              _factory;
    private readonly ILogger<VoyageEmbeddingProvider> _logger;
    private readonly string _apiKey;
    private readonly string _model;
    private readonly int    _dimensions;
    private readonly int    _maxBatchSize;
    private readonly int    _maxRetries;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy        = null,   // vi använder [JsonPropertyName] explicit
        DefaultIgnoreCondition      = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true
    };

    public string ModelName  => _model;
    public int    Dimensions => _dimensions;

    public VoyageEmbeddingProvider(
        IHttpClientFactory               factory,
        IConfiguration                   configuration,
        ILogger<VoyageEmbeddingProvider> logger)
    {
        _factory    = factory;
        _logger     = logger;
        _apiKey     = configuration["VoyageChatBot:ApiKey"]
            ?? throw new InvalidOperationException("VoyageChatBot:ApiKey saknas i konfigurationen.");
        _model        = configuration["Voyage:EmbeddingModel"]    ?? "voyage-3-large";
        _dimensions   = configuration.GetValue<int>("Voyage:EmbeddingDimensions", 1024);
        _maxBatchSize = configuration.GetValue<int>("Voyage:MaxBatchSize", 128);
        _maxRetries   = configuration.GetValue<int>("Voyage:MaxRetries", 2);
    }

    /// <inheritdoc/>
    public async Task<float[]> EmbedAsync(
        string             text,
        EmbeddingInputType inputType,
        CancellationToken  ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Text får inte vara tom.", nameof(text));

        var results = await EmbedBatchAsync([text], inputType, ct);
        return results[0];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IEnumerable<string> texts,
        EmbeddingInputType  inputType,
        CancellationToken   ct = default)
    {
        var list = texts?.ToList()
            ?? throw new ArgumentNullException(nameof(texts));

        if (list.Count == 0)
            throw new ArgumentException("Listan med texter får inte vara tom.", nameof(texts));

        if (list.Exists(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Listan innehåller tomma eller null-texter.", nameof(texts));

        var apiInputType  = ToApiInputType(inputType);
        var allEmbeddings = new List<float[]>(list.Count);
        int totalBatches  = (int)Math.Ceiling((double)list.Count / _maxBatchSize);

        for (int offset = 0; offset < list.Count; offset += _maxBatchSize)
        {
            int    batchIndex = offset / _maxBatchSize;
            var    batch      = list.Skip(offset).Take(_maxBatchSize).ToArray();
            var    sw         = Stopwatch.StartNew();

            var (embeddings, tokens) = await SendBatchWithRetryAsync(
                batch, apiInputType, batchIndex, totalBatches, ct);

            sw.Stop();

            _logger.LogInformation(
                "[Voyage] Batch {Batch}/{Total}: input_count={Count}, input_type={Type}, " +
                "latency_ms={Latency}, tokens_used={Tokens}.",
                batchIndex + 1, totalBatches, batch.Length, apiInputType,
                sw.ElapsedMilliseconds, tokens);

            allEmbeddings.AddRange(embeddings);
        }

        return allEmbeddings;
    }

    /// <inheritdoc/>
    public async Task<EmbeddingConnectivityResult> CheckConnectivityAsync(CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var (embeddings, tokens) = await SendBatchCoreAsync(["test"], "query", ct);
            sw.Stop();
            int actual = embeddings[0].Length;

            return new EmbeddingConnectivityResult(
                ProviderName:      "Voyage",
                Model:             _model,
                ApiReachable:      true,
                ExpectedDimensions: _dimensions,
                ActualDimensions:  actual,
                LatencyMs:         sw.ElapsedMilliseconds,
                TokensUsed:        tokens);
        }
        catch (Exception ex)
        {
            sw.Stop();
            // Maskera API-nyckel i felmeddelandet om det mot förmodan syns
            var safeMessage = ex.Message.Replace(_apiKey, "***MASKED***");

            return new EmbeddingConnectivityResult(
                ProviderName:      "Voyage",
                Model:             _model,
                ApiReachable:      false,
                ExpectedDimensions: _dimensions,
                ActualDimensions:  0,
                LatencyMs:         sw.ElapsedMilliseconds,
                TokensUsed:        0,
                ErrorMessage:      safeMessage);
        }
    }

    // ─── Privata hjälpmetoder ─────────────────────────────────────────────────

    private async Task<(float[][] Embeddings, int Tokens)> SendBatchWithRetryAsync(
        string[]          batch,
        string            apiInputType,
        int               batchIndex,
        int               totalBatches,
        CancellationToken ct)
    {
        Exception? lastException = null;

        for (int attempt = 0; attempt <= _maxRetries; attempt++)
        {
            if (attempt > 0)
            {
                // Exponentiell backoff: 1 s, 2 s, 4 s, …
                var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt - 1));
                _logger.LogWarning(
                    "[Voyage] Retry {Attempt}/{Max} för batch {Batch}/{Total} om {Delay}s.",
                    attempt, _maxRetries, batchIndex + 1, totalBatches, delay.TotalSeconds);

                await Task.Delay(delay, ct);
            }

            try
            {
                return await SendBatchCoreAsync(batch, apiInputType, ct);
            }
            catch (VoyageRetryableException ex) when (attempt < _maxRetries)
            {
                lastException = ex;
                _logger.LogWarning(ex,
                    "[Voyage] Retrybart fel (batch {Batch}, försök {Attempt}): {Message}",
                    batchIndex + 1, attempt + 1, ex.Message);
            }
        }

        throw new InvalidOperationException(
            $"Voyage API misslyckades efter {_maxRetries + 1} försök.",
            lastException);
    }

    private async Task<(float[][] Embeddings, int Tokens)> SendBatchCoreAsync(
        string[]          texts,
        string            apiInputType,
        CancellationToken ct)
    {
        var payload = new VoyageRequest
        {
            Input     = texts,
            Model     = _model,
            InputType = apiInputType
        };

        var json    = JsonSerializer.Serialize(payload, JsonOpts);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var http    = _factory.CreateClient("Voyage");
        using var request = new HttpRequestMessage(HttpMethod.Post, EmbeddingsPath)
        {
            Content = content
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new VoyageRetryableException("Nätverksfel mot Voyage API.", ex);
        }

        var statusCode = (int)response.StatusCode;

        if (statusCode == 429 || statusCode >= 500)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new VoyageRetryableException(
                $"Voyage returnerade {statusCode} (retrybart). Body: {body[..Math.Min(200, body.Length)]}");
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException(
                $"Voyage API returnerade {statusCode}: {body[..Math.Min(500, body.Length)]}");
        }

        var responseJson    = await response.Content.ReadAsStringAsync(ct);
        var voyageResponse  = JsonSerializer.Deserialize<VoyageResponse>(responseJson, JsonOpts)
            ?? throw new InvalidOperationException("Kunde inte tolka Voyage-svaret (null).");

        if (voyageResponse.Data is null || voyageResponse.Data.Length == 0)
            throw new InvalidOperationException("Voyage returnerade tomt data-fält.");

        var embeddings = voyageResponse.Data
            .OrderBy(d => d.Index)
            .Select(d =>
            {
                if (d.Embedding.Length != _dimensions)
                    throw new InvalidOperationException(
                        $"Voyage returnerade {d.Embedding.Length} dimensioner, " +
                        $"konfigurerat värde är {_dimensions}. " +
                        $"Kontrollera Voyage:EmbeddingDimensions i konfigurationen.");
                return d.Embedding;
            })
            .ToArray();

        return (embeddings, voyageResponse.Usage?.TotalTokens ?? 0);
    }

    private static string ToApiInputType(EmbeddingInputType inputType) => inputType switch
    {
        EmbeddingInputType.Document => "document",
        EmbeddingInputType.Query    => "query",
        _                           => "document"
    };

    // ─── Privata DTO-typer för Voyage API ────────────────────────────────────

    private sealed class VoyageRequest
    {
        [JsonPropertyName("input")]      public string[] Input     { get; init; } = [];
        [JsonPropertyName("model")]      public string   Model     { get; init; } = "";
        [JsonPropertyName("input_type")] public string   InputType { get; init; } = "document";
    }

    private sealed class VoyageResponse
    {
        [JsonPropertyName("data")]  public VoyageEmbeddingItem[] Data  { get; init; } = [];
        [JsonPropertyName("usage")] public VoyageUsage?          Usage { get; init; }
    }

    private sealed class VoyageEmbeddingItem
    {
        [JsonPropertyName("embedding")] public float[] Embedding { get; init; } = [];
        [JsonPropertyName("index")]     public int     Index     { get; init; }
    }

    private sealed class VoyageUsage
    {
        [JsonPropertyName("total_tokens")] public int TotalTokens { get; init; }
    }

    /// <summary>Undantag för HTTP-fel som bör retryas (429, 5xx, nätverksfel).</summary>
    private sealed class VoyageRetryableException : Exception
    {
        public VoyageRetryableException(string message) : base(message) { }
        public VoyageRetryableException(string message, Exception inner) : base(message, inner) { }
    }
}
