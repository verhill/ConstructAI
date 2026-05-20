using ConstructAI.Application.Models.House3D;

namespace ConstructAI.Application.Interfaces;

public interface ICloudinaryImageService
{
    Task<CloudinaryImage> FetchImageAsync(string cloudinaryUrl, CancellationToken ct = default);
}
