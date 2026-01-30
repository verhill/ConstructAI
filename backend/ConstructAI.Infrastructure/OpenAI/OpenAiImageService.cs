using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ConstructAI.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace ConstructAI.Infrastructure.OpenAI;

public class OpenAiImageService : IImageGenerationService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;

    public OpenAiImageService(IHttpClientFactory httpClientFactory, IConfiguration config)
    {
        _httpClientFactory = httpClientFactory;
        _config = config;
    }

    public async Task<string> GenerateConceptImageAsync(string finalPrompt, string size, CancellationToken ct)
    {
        var apiKey = _config["OPENAI_API_KEY"] ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("OPENAI_API_KEY saknas.");

        var client = _httpClientFactory.CreateClient("OpenAI");

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/images/generations");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var payload = new
        {
            model = "gpt-image-1",
            prompt = finalPrompt,
            size = size,
            n = 1,
            output_format = "png"
        };

        req.Content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json"
        );

        using var resp = await client.SendAsync(req, ct);
        var raw = await resp.Content.ReadAsStringAsync(ct);

        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"OpenAI error {(int)resp.StatusCode}: {raw}");

        using var doc = JsonDocument.Parse(raw);

        var b64 = doc.RootElement
            .GetProperty("data")[0]
            .GetProperty("b64_json")
            .GetString();

        if (string.IsNullOrWhiteSpace(b64))
            throw new InvalidOperationException("Ingen bild returnerades (b64_json saknas).");

        return $"data:image/png;base64,{b64}";
    }
}
