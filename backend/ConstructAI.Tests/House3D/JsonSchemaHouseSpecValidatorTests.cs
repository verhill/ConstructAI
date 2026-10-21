using ConstructAI.Infrastructure.House3D;
using Xunit;

namespace ConstructAI.Tests.House3D;

public class JsonSchemaHouseSpecValidatorTests
{
    // Schemat länkas från ConstructAI.Api/Schemas/ och kopieras till bin/ vid build
    private static readonly string SchemaJson = File.ReadAllText(
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Schemas", "house-3d-model.schema.json"));

    private readonly JsonSchemaHouseSpecValidator _sut = new(SchemaJson);

    // modelHash: 64 versala hex-tecken krävs av schemat (^[0-9A-F]{64}$)
    private const string ValidHash = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    private const string ValidJson = $$"""
        {
          "sceneSetup": {
            "backgroundColor": "#87ceeb",
            "cameraPosition": [15, 12, 15],
            "cameraTarget": [0, 2, 0]
          },
          "lights": [{
            "type": "AmbientLight",
            "color": "#ffffff",
            "intensity": 0.8,
            "position": [0, 10, 0],
            "castShadow": false
          }],
          "meshes": [{
            "name": "building_main",
            "geometry": { "type": "BoxGeometry", "params": {} },
            "material": {
              "type": "MeshStandardMaterial",
              "color": "#c8b89a",
              "roughness": 0.8,
              "metalness": 0.0,
              "transparent": false,
              "opacity": 1.0
            },
            "position": [0, 2, 0],
            "rotation": [0, 0, 0],
            "castShadow": true,
            "receiveShadow": true
          }],
          "completeThreejsCode": "// scene",
          "modelHash": "{{ValidHash}}"
        }
        """;

    [Fact]
    public void Validate_ValidJson_ReturnsIsValidTrue()
    {
        var result = _sut.Validate(ValidJson);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_MissingSceneSetup_ReturnsIsValidFalse()
    {
        var json = $$"""
            {
              "lights": [{ "type": "AmbientLight", "color": "#ffffff", "intensity": 1.0, "position": [0,10,0], "castShadow": false }],
              "meshes": [{
                "name": "x",
                "geometry": { "type": "BoxGeometry", "params": {} },
                "material": { "type": "MeshStandardMaterial", "color": "#aabbcc", "roughness": 0.5, "metalness": 0.0, "transparent": false, "opacity": 1.0 },
                "position": [0,0,0], "rotation": [0,0,0], "castShadow": true, "receiveShadow": true
              }],
              "completeThreejsCode": "code",
              "modelHash": "{{ValidHash}}"
            }
            """;

        var result = _sut.Validate(json);

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void Validate_EmptyObject_ReturnsIsValidFalseWithErrors()
    {
        var result = _sut.Validate("{}");

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }
}
