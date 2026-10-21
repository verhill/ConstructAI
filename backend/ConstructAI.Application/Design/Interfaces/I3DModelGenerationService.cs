using ConstructAI.Application.Design.Models;

namespace ConstructAI.Application.Design.Interfaces;

public interface I3DModelGenerationService
{
    Task<HouseGeometry3DResult> GenerateHouseGeometryAsync(
        string conceptImageUrl,
        string shapeKey,
        int floors,
        string? shapeImageUrl,
        CancellationToken ct);
}
