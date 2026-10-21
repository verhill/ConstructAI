using ConstructAI.Application.House3D.Interfaces;
using ConstructAI.Application.House3D.Models;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Infrastructure.House3D;

public sealed class CloudinaryImageService : ICloudinaryImageService
{
    private static readonly Uri CloudinaryBaseUri = new("https://res.cloudinary.com/");

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<CloudinaryImageService> _logger;

    public CloudinaryImageService(
        IHttpClientFactory httpClientFactory,
        ILogger<CloudinaryImageService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<CloudinaryImage> FetchImageAsync(string cloudinaryUrl, CancellationToken ct = default)
    {
        ValidateCloudinaryUrl(cloudinaryUrl);

        _logger.LogInformation("Fetching Cloudinary image: {Url}", cloudinaryUrl);

        using var client = _httpClientFactory.CreateClient("Cloudinary");

        using var response = await client.GetAsync(cloudinaryUrl, ct);
        response.EnsureSuccessStatusCode();

        var mediaType = DetectMediaType(response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        var base64 = Convert.ToBase64String(bytes);

        _logger.LogInformation(
            "Fetched {Bytes} bytes ({MediaType}) from {Url}",
            bytes.Length, mediaType, cloudinaryUrl);

        return new CloudinaryImage { Base64 = base64, MediaType = mediaType };
    }

    private static void ValidateCloudinaryUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("Cloudinary URL cannot be empty.", nameof(url));

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException($"Invalid URL format: {url}", nameof(url));

        if (!uri.AbsoluteUri.StartsWith(CloudinaryBaseUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(
                $"URL must be from res.cloudinary.com, got: {url}", nameof(url));
    }

    private static string DetectMediaType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
            return "image/jpeg";

        return contentType.ToLowerInvariant() switch
        {
            "image/png"  => "image/png",
            "image/webp" => "image/webp",
            "image/gif"  => "image/gif",
            _            => "image/jpeg"
        };
    }
}
