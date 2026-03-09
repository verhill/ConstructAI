using ConstructAI.Application.Models.Model3D;

namespace ConstructAI.Application.Interfaces;

public interface I3DModelGenerationService
{
    Task<HouseGeometry3DResult> GenerateHouseGeometryAsync(
        string conceptImageUrl,
        string shapeKey,
        int floors,
        string? shapeImageUrl,
        CancellationToken ct);
}
