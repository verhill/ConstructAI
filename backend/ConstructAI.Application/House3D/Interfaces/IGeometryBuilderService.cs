using ConstructAI.Application.Models.House3D;
using ConstructAI.Application.Models.Model3D;

namespace ConstructAI.Application.Interfaces;

public interface IGeometryBuilderService
{
    /// <summary>
    /// Converts a GeneratedPrompt (from image analysis) into a HouseGeometry3DResult
    /// that matches the HouseGeometry3D TypeScript interface and can be rendered by SceneBuilder.
    /// </summary>
    HouseGeometry3DResult Build(GeneratedPrompt prompt);
}
