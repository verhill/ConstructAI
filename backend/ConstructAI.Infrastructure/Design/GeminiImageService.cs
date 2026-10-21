using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ConstructAI.Application.Design.Interfaces;
using ConstructAI.Application.Design.Models;
using Microsoft.Extensions.Configuration;

namespace ConstructAI.Infrastructure.Design;

public class GeminiImageService : IImageGenerationService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    // Backoff för transienta fel (503 m.fl.). Antal element = antal retries.
    private static readonly int[] RetryDelaysMs = [1000, 3000, 5000];

    public GeminiImageService(IHttpClientFactory httpClientFactory, IConfiguration config)
    {
        _httpClientFactory = httpClientFactory;
        _config = config;
    }

    public async Task<ConceptImageGenerationResult> GenerateConceptImageAsync(
        string finalPrompt,
        string size,
        CancellationToken ct,
        string? shapeImageUrl = null)
    {
        var apiKey =
            _config["GemIMAGEgen:ApiKey"] ??
            Environment.GetEnvironmentVariable("GEMINI_IMAGE_API_KEY");

        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Gemini API-nyckel saknas (GemIMAGEgen:ApiKey).");

        var aspectRatio = MapSizeToAspectRatio(size);

        var client = _httpClientFactory.CreateClient("Gemini");
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/imagen-4.0-generate-001:predict?key={apiKey}";

        var payload = new
        {
            instances = new[]
            {
                new { prompt = finalPrompt }
            },
            parameters = new
            {
                sampleCount = 1,
                aspectRatio
            }
        };

        var body = JsonSerializer.Serialize(payload, JsonOptions);

        string raw = string.Empty;
        for (var attempt = 0; ; attempt++)
        {
            // Ny request per försök – HttpRequestMessage får inte återanvändas.
            using var req = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };

            using var resp = await client.SendAsync(req, ct);
            raw = await resp.Content.ReadAsStringAsync(ct);

            if (resp.IsSuccessStatusCode)
                break;

            // Försök igen vid transienta fel (503 Service Unavailable) tills retries är slut.
            if ((int)resp.StatusCode == 503 && attempt < RetryDelaysMs.Length)
            {
                await Task.Delay(RetryDelaysMs[attempt], ct);
                continue;
            }

            throw new InvalidOperationException($"Gemini Imagen error {(int)resp.StatusCode}: {raw}");
        }

        using var doc = JsonDocument.Parse(raw);

        var predictions = doc.RootElement.GetProperty("predictions");
        if (predictions.GetArrayLength() == 0)
            throw new InvalidOperationException("Gemini returnerade inga bilder.");

        var first = predictions[0];

        string b64;
        if (first.TryGetProperty("bytesBase64Encoded", out var b64Prop))
            b64 = b64Prop.GetString() ?? throw new InvalidOperationException("bytesBase64Encoded är null.");
        else
            throw new InvalidOperationException("Gemini svar saknar bytesBase64Encoded.");

        var mimeType = first.TryGetProperty("mimeType", out var mimeProp)
            ? mimeProp.GetString() ?? "image/png"
            : "image/png";

        return new ConceptImageGenerationResult
        {
            ImageDataUrl = $"data:{mimeType};base64,{b64}",
            OriginalPrompt = finalPrompt,
            PromptUsedForImage = finalPrompt,
            RefinedPrompt = null,
            Debug = null
        };
    }

    private static string MapSizeToAspectRatio(string size) => size switch
    {
        "1536x1024" => "4:3",
        "1024x1536" => "3:4",
        _ => "1:1"
    };
}
