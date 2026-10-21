using ConstructAI.Application.Design.Models;
using ConstructAI.Application.House3D.Models;

namespace ConstructAI.Application.House3D.Interfaces;

public interface IGeometryBuilderService
{
    /// <summary>
    /// Converts a GeneratedPrompt (from image analysis) into a HouseGeometry3DResult
    /// that matches the HouseGeometry3D TypeScript interface and can be rendered by SceneBuilder.
    /// </summary>
    HouseGeometry3DResult Build(GeneratedPrompt prompt);
}
