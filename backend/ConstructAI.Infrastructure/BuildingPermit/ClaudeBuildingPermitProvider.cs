using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ConstructAI.Application.Interfaces;
using ConstructAI.Infrastructure.Prompts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Infrastructure.Anthropic;

/// <summary>
/// Skickar bygglovsfrågor till Claude (claude-sonnet-4-6) via Anthropic Messages API.
/// Använder named HttpClient "AnthropicChatBot".
/// Läser API-nyckel från konfigurationsnyckeln ClaudeChatBot:ApiKey.
/// </summary>
public sealed class ClaudeBuildingPermitProvider : IBuildingPermitChatProvider
{
    private const string AnthropicEndpoint = "https://api.anthropic.com/v1/messages";
    private const string AnthropicVersion  = "2023-06-01";

    private readonly IHttpClientFactory              _httpClientFactory;
    private readonly ILogger<ClaudeBuildingPermitProvider> _logger;
    private readonly string _apiKey;
    private readonly string _model;
    private readonly int    _maxTokens;

    public ClaudeBuildingPermitProvider(
        IHttpClientFactory              httpClientFactory,
        IConfiguration                  configuration,
        ILogger<ClaudeBuildingPermitProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger            = logger;
        _apiKey            = configuration["ClaudeChatBot:ApiKey"]
            ?? throw new InvalidOperationException("ClaudeChatBot:ApiKey saknas i konfigurationen.");
        _model     = configuration["ClaudeChatBot:PromptModel"] ?? "claude-sonnet-4-6";
        _maxTokens = int.TryParse(configuration["Anthropic:MaxTokens"], out var mt) ? mt : 2048;
    }

    /// <inheritdoc/>
    public async Task<string> AskAsync(string userQuestion, string context, CancellationToken ct = default)
    {
        var requestId = Guid.NewGuid().ToString("N")[..8];
        var sw        = Stopwatch.StartNew();

        _logger.LogInformation(
            "[ChatBot:{RequestId}] Skickar fråga till {Model}. Kontextlängd: {ContextLength} tecken.",
            requestId, _model, context.Length);

        var userMessage = $"Fråga: {userQuestion}\n\n<context>\n{context}\n</context>";

        var payload = new
        {
            model      = _model,
            max_tokens = _maxTokens,
            system     = BuildingPermitSystemPrompt.Text,
            messages   = new[]
            {
                new { role = "user", content = userMessage }
            }
        };

        var json    = JsonSerializer.Serialize(payload, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var http    = _httpClientFactory.CreateClient("AnthropicChatBot");
        using var request = new HttpRequestMessage(HttpMethod.Post, AnthropicEndpoint)
        {
            Content = content
        };
        request.Headers.Add("x-api-key", _apiKey);
        request.Headers.Add("anthropic-version", AnthropicVersion);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ChatBot:{RequestId}] HTTP-anrop misslyckades.", requestId);
            throw;
        }

        var responseBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "[ChatBot:{RequestId}] Anthropic returnerade {StatusCode}: {Body}",
                requestId, (int)response.StatusCode, responseBody);
            throw new InvalidOperationException(
                $"Anthropic API returnerade {(int)response.StatusCode}: {responseBody}");
        }

        sw.Stop();
        var doc         = JsonNode.Parse(responseBody)!;
        var answerText  = doc["content"]?[0]?["text"]?.GetValue<string>()
            ?? throw new InvalidOperationException("Kunde inte läsa 'content[0].text' från Anthropic-svaret.");

        var inputTokens  = doc["usage"]?["input_tokens"]?.GetValue<int>()  ?? -1;
        var outputTokens = doc["usage"]?["output_tokens"]?.GetValue<int>() ?? -1;

        _logger.LogInformation(
            "[ChatBot:{RequestId}] Svar mottaget. Latens: {Ms} ms. Tokens in/ut: {In}/{Out}.",
            requestId, sw.ElapsedMilliseconds, inputTokens, outputTokens);

        return answerText;
    }
}
