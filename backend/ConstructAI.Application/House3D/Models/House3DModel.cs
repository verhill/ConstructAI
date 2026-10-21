using System.Text.Json.Nodes;

namespace ConstructAI.Application.House3D.Models;

public class House3DModel
{
    public SceneSetupSpec SceneSetup { get; set; } = new();
    public List<LightSpec> Lights { get; set; } = new();
    public List<MeshSpec> Meshes { get; set; } = new();
    public string CompleteThreejsCode { get; set; } = "";
    public string ModelHash { get; set; } = "";
}

public class SceneSetupSpec
{
    public string BackgroundColor { get; set; } = "#87ceeb";
    public double[] CameraPosition { get; set; } = [15, 10, 15];
    public double[] CameraTarget { get; set; } = [0, 3, 0];
}

public class LightSpec
{
    public string Type { get; set; } = "DirectionalLight";
    public string Color { get; set; } = "#ffffff";
    public double Intensity { get; set; } = 1.0;
    public double[] Position { get; set; } = [10, 20, 10];
    public bool CastShadow { get; set; } = true;
}

public class MeshSpec
{
    public string Name { get; set; } = "";
    public GeometrySpec Geometry { get; set; } = new();
    public MaterialSpec Material { get; set; } = new();
    public double[] Position { get; set; } = [0, 0, 0];
    public double[] Rotation { get; set; } = [0, 0, 0];
    public bool CastShadow { get; set; } = true;
    public bool ReceiveShadow { get; set; } = true;
}

public class GeometrySpec
{
    public string Type { get; set; } = "BoxGeometry";
    public JsonNode? Params { get; set; }
}

public class MaterialSpec
{
    public string Type { get; set; } = "MeshStandardMaterial";
    public string Color { get; set; } = "#ffffff";
    public double Roughness { get; set; } = 0.8;
    public double Metalness { get; set; } = 0.0;
    public bool Transparent { get; set; } = false;
    public double Opacity { get; set; } = 1.0;
}
