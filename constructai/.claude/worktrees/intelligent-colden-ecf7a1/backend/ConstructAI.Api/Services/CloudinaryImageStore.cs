using CloudinaryDotNet;
using CloudinaryDotNet.Actions;

namespace ConstructAI.Api.Services;

public interface IImageStore
{
    Task<(string secureUrl, string publicId)> UploadDataUrlAsync(string dataUrl, string folder, CancellationToken ct);
}

public sealed class CloudinaryImageStore : IImageStore
{
    private readonly Cloudinary _cloudinary;

    public CloudinaryImageStore(IConfiguration config)
    {
        var cloudName = config["Cloudinary:CloudName"];
        var apiKey = config["Cloudinary:ApiKey"];
        var apiSecret = config["Cloudinary:ApiSecret"];

        if (string.IsNullOrWhiteSpace(cloudName) ||
            string.IsNullOrWhiteSpace(apiKey) ||
            string.IsNullOrWhiteSpace(apiSecret))
        {
            throw new InvalidOperationException("Cloudinary credentials saknas (Cloudinary:CloudName/ApiKey/ApiSecret).");
        }

        _cloudinary = new Cloudinary(new Account(cloudName, apiKey, apiSecret))
        {
            Api = { Secure = true }
        };
    }

    public async Task<(string secureUrl, string publicId)> UploadDataUrlAsync(string dataUrl, string folder, CancellationToken ct)
    {
        // Cloudinary kan ta data-url direkt som "FileDescription"
        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(dataUrl),
            Folder = folder,
            UseFilename = false,
            UniqueFilename = true,
            Overwrite = false
        };

        var result = await _cloudinary.UploadAsync(uploadParams, ct);
        if (result.StatusCode is not System.Net.HttpStatusCode.OK and not System.Net.HttpStatusCode.Created)
        {
            throw new InvalidOperationException($"Cloudinary upload misslyckades: {result.Error?.Message}");
        }

        return (result.SecureUrl.ToString(), result.PublicId);
    }
}
