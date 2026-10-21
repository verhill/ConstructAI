using ConstructAI.Application.House3D.Models;
using ConstructAI.Application.House3D.Services;
using Xunit;

namespace ConstructAI.Tests.House3D;

public class GeometryBuilderServiceTests
{
    private readonly GeometryBuilderService _sut = new();

    // ── Footprint mapping ────────────────────────────────────────────────────

    [Theory]
    [InlineData("rectangle", "rectangle")]
    [InlineData("",          "rectangle")]   // unknown → default
    [InlineData("square",    "square")]
    [InlineData("lshape",    "lshape")]
    [InlineData("l_shape",   "lshape")]      // alias form
    [InlineData("ushape",    "ushape")]
    [InlineData("u_shape",   "ushape")]      // alias form
    public void Build_ReturnsCorrectFootprint(string shape, string expected)
    {
        var prompt = MakePrompt(shape);

        var result = _sut.Build(prompt);

        Assert.Equal(expected, result.Building.Footprint);
    }

    // ── ExteriorMaterial — wood med mörk hex ────────────────────────────────

    [Fact]
    public void Build_WoodDarkHex_ExteriorMaterialContainsWood()
    {
        var prompt = MakePrompt("rectangle", facadeMaterial: "wood", colorHex: "#1a1a1a");

        var result = _sut.Build(prompt);

        Assert.Contains("wood", result.ExteriorMaterial, StringComparison.OrdinalIgnoreCase);
    }

    // ── ExteriorMaterial — plaster ger concrete_plaster (puts-nyckeln) ──────

    [Fact]
    public void Build_Plaster_ExteriorMaterialIsConcreatePlaster()
    {
        var prompt = MakePrompt("rectangle", facadeMaterial: "plaster", colorHex: "#f0ede8");

        var result = _sut.Build(prompt);

        Assert.Equal("concrete_plaster", result.ExteriorMaterial);
    }

    // ── RoofMaterial — metal ger dark_metal (roof_metal-nyckeln) ────────────

    [Fact]
    public void Build_MetalRoof_RoofMaterialIsDarkMetal()
    {
        var prompt = MakePrompt("rectangle", roofMaterial: "metal", roofColorHex: "#555555");

        var result = _sut.Build(prompt);

        Assert.Equal("dark_metal", result.RoofMaterial);
    }

    // ── ModelHash — determinism ──────────────────────────────────────────────

    [Fact]
    public void Build_SameInput_ProducesIdenticalModelHash()
    {
        var prompt = MakePrompt("rectangle");

        var hash1 = _sut.Build(prompt).ModelHash;
        var hash2 = _sut.Build(prompt).ModelHash;

        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void Build_DifferentSelectedHouseShape_ProducesDifferentModelHash()
    {
        var hash1 = _sut.Build(MakePrompt("rectangle")).ModelHash;
        var hash2 = _sut.Build(MakePrompt("lshape")).ModelHash;

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void Build_ModelHash_Is64CharUppercaseHex()
    {
        var hash = _sut.Build(MakePrompt("rectangle")).ModelHash;

        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9A-F]{64}$", hash);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static GeneratedPrompt MakePrompt(
        string shape,
        string facadeMaterial = "plaster",
        string colorHex       = "#cccccc",
        string roofMaterial   = "tile",
        string roofColorHex   = "#333333") => new()
    {
        SelectedHouseShape = shape,
        ArchitecturalStyle = "modern",
        Dimensions = new DimensionsSpec { WidthRatio = 1.0, DepthRatio = 1.0, HeightRatio = 1.0, Floors = 2 },
        Facade  = new FacadeAnalysis  { Material = facadeMaterial, ColorHex = colorHex, Orientation = "vertical" },
        Roof    = new RoofAnalysis    { Type = "gabled", Material = roofMaterial, ColorHex = roofColorHex, PitchDegrees = 35 },
        Windows = new WindowsAnalysis { Shape = "rectangular", CasingMaterial = "wood", CasingColorHex = "#ffffff", Facades = new() },
        Door    = new DoorAnalysis    { Side = "front", Material = "wood", ColorHex = "#4a3728", HasCanopy = false },
        Extras  = new ExtrasAnalysis  { HasChimney = false, HasGutters = true, HasBalcony = false },
    };
}
