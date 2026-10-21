using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ConstructAI.Application.BuildingPermit.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Infrastructure.BuildingPermit.Riksdagen;

/// <summary>
/// Hämtar gällande lagtext från riksdagens öppna API (data.riksdagen.se).
///
/// Primär endpoint:   GET /dokument/sfs-{år}-{nr}.json  — JSON med inbäddad HTML
/// Fallback endpoint: GET /dokument/sfs-{år}-{nr}       — rå HTML
///
/// JSON-respons format (relevanta fält):
/// {
///   "dokumentstatus": {
///     "dokument":       { "html": "..." },
///     "dokumentuppgift": {
///       "uppgift": [
///         { "kod": "utfardad",         "text": "2010-07-01"      },
///         { "kod": "andrattillochmed", "text": "t.o.m. SFS 2026:66" }
///       ]
///     }
///   }
/// }
/// </summary>
public sealed class RiksdagenLawSourceProvider : ILawSourceProvider
{
    private readonly IHttpClientFactory                   _httpClientFactory;
    private readonly ILogger<RiksdagenLawSourceProvider> _logger;
    private readonly int                                  _maxRetries;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // Extraherar "SFS XXXX:NNN" ur t.ex. "t.o.m. SFS 2026:66"
    private static readonly Regex SfsInTextRegex = new(
        @"SFS\s+(\d{4}:\d+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public RiksdagenLawSourceProvider(
        IHttpClientFactory                    httpClientFactory,
        IConfiguration                        configuration,
        ILogger<RiksdagenLawSourceProvider>   logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger            = logger;
        _maxRetries        = configuration.GetValue<int>("Riksdagen:MaxRetries", 2);
    }

    /// <inheritdoc/>
    public async Task<LawDocument> FetchAsync(
        string            sfsNumber,
        int?              chapter = null,
        CancellationToken ct      = default)
    {
        if (!chapter.HasValue)
            throw new NotSupportedException(
                "chapter=null (alla kapitel) stöds inte ännu. Ange ett specifikt kapitelnummer.");

        var sw    = Stopwatch.StartNew();
        var docId = $"sfs-{sfsNumber.Replace(':', '-')}";

        _logger.LogInformation(
            "[Riksdagen] Hämtar SFS {SfsNumber}, kapitel={Chapter}, docId={DocId}",
            sfsNumber, chapter, docId);

        var (htmlContent, latestAmendment, validFrom) =
            await FetchDocumentAsync(docId, sfsNumber, ct);

        if (string.IsNullOrWhiteSpace(htmlContent))
            throw new InvalidOperationException(
                $"Tom lagtext från riksdagen.se för SFS {sfsNumber} (docId={docId}).");

        // Skicka rå HTML direkt till parsern — System.Text.Json har redan avescapat \u003c osv.
        var paragraphs = LawTextParser.ParseChapter(htmlContent, chapter.Value);

        sw.Stop();

        _logger.LogInformation(
            "[Riksdagen] Hämtade SFS {SfsNumber}, kapitel={Chapter}, " +
            "amendment={Amendment}, paragrafer={Count}, latency_ms={Ms}",
            sfsNumber, chapter, latestAmendment, paragraphs.Count, sw.ElapsedMilliseconds);

        if (paragraphs.Count == 0)
            _logger.LogWarning(
                "[Riksdagen] Inga paragrafer hittades i kapitel {Chapter} för SFS {SfsNumber}. " +
                "Kontrollera att parsningslogiken matchar riksdagens aktuella HTML-format.",
                chapter, sfsNumber);

        var sourceUrl = $"https://data.riksdagen.se/dokument/{docId}";

        return new LawDocument(
            SfsNumber:       sfsNumber,
            Title:           $"SFS {sfsNumber}",
            LatestAmendment: latestAmendment ?? $"SFS {sfsNumber}",
            ValidFrom:       validFrom,
            SourceUrl:       sourceUrl,
            Paragraphs:      paragraphs);
    }

    // ─── Privata hjälpmetoder ──────────────────────────────────────────────────

    /// <summary>
    /// Hämtar HTML, senaste ändring och ikraftträdandedatum.
    /// Försöker JSON-endpointen först; faller tillbaka på HTML-endpoint.
    /// </summary>
    private async Task<(string? Html, string? LatestAmendment, DateTimeOffset? ValidFrom)>
        FetchDocumentAsync(string docId, string sfsNumber, CancellationToken ct)
    {
        var client   = _httpClientFactory.CreateClient("Riksdagen");
        string? json = null;

        try
        {
            var resp = await SendWithRetryAsync(client, $"/dokument/{docId}.json", ct);
            if (resp.IsSuccessStatusCode)
                json = await resp.Content.ReadAsStringAsync(ct);
            else
                _logger.LogWarning(
                    "[Riksdagen] JSON-endpoint svarade {Status} för {DocId}. Försöker HTML-fallback.",
                    (int)resp.StatusCode, docId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex,
                "[Riksdagen] JSON-endpoint misslyckades för {DocId}. Försöker HTML-fallback.", docId);
        }

        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<RiksdagenResponse>(json, JsonOpts);
                var status = parsed?.Dokumentstatus;

                if (status?.Dokument?.Html is { Length: > 0 } html)
                {
                    var (amendment, validFrom) = ExtractMetadata(status, sfsNumber);

                    _logger.LogInformation(
                        "[Riksdagen] JSON parsad: html_length={HtmlLen}, amendment={Amendment}, validFrom={ValidFrom}",
                        html.Length, amendment, validFrom);

                    return (html, amendment, validFrom);
                }

                _logger.LogWarning(
                    "[Riksdagen] dokumentstatus.dokument.html är tom för {DocId}. " +
                    "JSON (första 300 tecken): {Preview}",
                    docId, json.Length > 300 ? json[..300] : json);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "[Riksdagen] JSON-parsning misslyckades för {DocId}.", docId);
            }
        }

        // HTML-fallback — ingen dokumentuppgift-metadata tillgänglig
        _logger.LogInformation("[Riksdagen] Hämtar HTML-fallback för {DocId}.", docId);
        var htmlResp = await SendWithRetryAsync(client, $"/dokument/{docId}", ct);
        htmlResp.EnsureSuccessStatusCode();
        var rawHtml = await htmlResp.Content.ReadAsStringAsync(ct);
        return (rawHtml, null, null);
    }

    /// <summary>
    /// Extraherar senaste ändring ("SFS XXXX:NNN") och ikraftträdandedatum
    /// ur dokumentuppgift.uppgift-listan.
    /// </summary>
    private static (string? Amendment, DateTimeOffset? ValidFrom) ExtractMetadata(
        DokumentStatus status, string sfsNumber)
    {
        var uppgifter = status.Dokumentuppgift?.Uppgift ?? [];

        // "andrattillochmed" → "t.o.m. SFS 2026:66"
        var andradText = uppgifter
            .FirstOrDefault(u => string.Equals(u.Kod, "andrattillochmed", StringComparison.OrdinalIgnoreCase))
            ?.Text;

        string? amendment = null;
        if (!string.IsNullOrEmpty(andradText))
        {
            var m = SfsInTextRegex.Match(andradText);
            if (m.Success) amendment = $"SFS {m.Groups[1].Value}";
        }

        // "utfardad" → "2010-07-01"
        var utfardad = uppgifter
            .FirstOrDefault(u => string.Equals(u.Kod, "utfardad", StringComparison.OrdinalIgnoreCase))
            ?.Text;

        DateTimeOffset? validFrom = null;
        if (!string.IsNullOrEmpty(utfardad) &&
            DateTimeOffset.TryParse(utfardad, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dto))
            validFrom = dto;

        return (amendment, validFrom);
    }

    /// <summary>
    /// GET med exponentiell backoff vid HTTP 5xx (max _maxRetries försök).
    /// </summary>
    private async Task<HttpResponseMessage> SendWithRetryAsync(
        HttpClient client, string url, CancellationToken ct)
    {
        int attempt = 0;
        while (true)
        {
            attempt++;
            var response = await client.GetAsync(url, ct);

            if (response.IsSuccessStatusCode ||
                (int)response.StatusCode < 500 ||
                attempt > _maxRetries)
                return response;

            var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt - 1));
            _logger.LogWarning(
                "[Riksdagen] HTTP {Status} för {Url}. Retry {Attempt}/{Max} om {Delay}s.",
                (int)response.StatusCode, url, attempt, _maxRetries, delay.TotalSeconds);

            await Task.Delay(delay, ct);
        }
    }

    // ─── Privata JSON-DTOs ────────────────────────────────────────────────────

    private sealed record RiksdagenResponse(
        [property: JsonPropertyName("dokumentstatus")] DokumentStatus? Dokumentstatus);

    private sealed record DokumentStatus(
        [property: JsonPropertyName("dokument")]        Dokument?        Dokument,
        [property: JsonPropertyName("dokumentuppgift")] DokumentUppgift? Dokumentuppgift);

    private sealed record Dokument(
        [property: JsonPropertyName("html")]         string? Html,
        [property: JsonPropertyName("dokumentnamn")] string? Dokumentnamn);

    private sealed record DokumentUppgift(
        [property: JsonPropertyName("uppgift")] List<Uppgift>? Uppgift);

    private sealed record Uppgift(
        [property: JsonPropertyName("kod")]  string? Kod,
        [property: JsonPropertyName("text")] string? Text);
}
