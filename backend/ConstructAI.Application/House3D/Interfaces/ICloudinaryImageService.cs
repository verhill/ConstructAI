using ConstructAI.Application.House3D.Models;

namespace ConstructAI.Application.House3D.Interfaces;

public interface ICloudinaryImageService
{
    Task<CloudinaryImage> FetchImageAsync(string cloudinaryUrl, CancellationToken ct = default);
}
