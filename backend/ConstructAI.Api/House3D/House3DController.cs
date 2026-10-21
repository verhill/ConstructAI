using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ConstructAI.Application.Design.Models;
using ConstructAI.Application.House3D.Interfaces;
using ConstructAI.Application.House3D.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace ConstructAI.Api.House3D;

[ApiController]
[Route("api/house3d")]
public class House3DController : ControllerBase
{
    private static readonly TimeSpan  CacheTtl    = TimeSpan.FromHours(24);
    private static readonly string[]  ValidShapes = ["rectangle", "square", "lshape", "ushape"];

    private readonly ICloudinaryImageService    _cloudinaryService;
    private readonly IClaude3DPromptService     _promptService;
    private readonly IClaude3DGenerationService _generationService;
    private readonly IGeometryBuilderService    _geometryBuilder;
    private readonly IMemoryCache               _cache;
    private readonly ILogger<House3DController> _logger;

    public House3DController(
        ICloudinaryImageService cloudinaryService,
        IClaude3DPromptService promptService,
        IClaude3DGenerationService generationService,
        IGeometryBuilderService geometryBuilder,
        IMemoryCache cache,
        ILogger<House3DController> logger)
    {
        _cloudinaryService  = cloudinaryService;
        _promptService      = promptService;
        _generationService  = generationService;
        _geometryBuilder    = geometryBuilder;
        _cache              = cache;
        _logger             = logger;
    }

    /// <summary>
    /// Generates a complete 3D house model from a Cloudinary exterior image and a user-chosen shape.
    /// Step 1: Claude analyzes the exterior image for visual/material properties.
    /// Step 1b: GeometryBuilderService maps the analysis to HouseGeometry3DResult (shape locked from request).
    /// Step 2: Claude3DGenerationService produces a mesh-based House3DModel.
    /// Results are cached 24 hours using a deterministic key.
    /// </summary>
    [HttpPost("generate")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(House3DResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Generate(
        [FromBody] GenerateHouse3DRequest request,
        CancellationToken ct)
    {
        var validationError = ValidateRequest(request);
        if (validationError is not null)
            return BadRequest(new { error = validationError });

        var cacheKey = ComputeCacheKey(request.ExteriorUrl, request.HouseShape);

        if (_cache.TryGetValue(cacheKey, out House3DResponse? cached) && cached is not null)
        {
            _logger.LogInformation("Cache hit for key {CacheKey}", cacheKey);
            return Ok(cached);
        }

        _logger.LogInformation("Cache miss — starting pipeline for key {CacheKey}", cacheKey);

        // Fetch exterior image (always required). Fetch platta image when lshape + URL provided.
        _logger.LogInformation("Fetching exterior image...");
        CloudinaryImage exteriorImage;
        try
        {
            exteriorImage = await _cloudinaryService.FetchImageAsync(request.ExteriorUrl, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch exterior image from Cloudinary");
            return BadRequest(new { error = $"Kunde inte hämta exteriörbilden från Cloudinary: {ex.Message}" });
        }

        var dummy = new CloudinaryImage();
        CloudinaryImage plattaImage = dummy;
        if (request.HouseShape.Equals("lshape", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(request.PlattaUrl) &&
            request.PlattaUrl.StartsWith("https://res.cloudinary.com/", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation("Fetching platta image for L-shape proportion analysis...");
            try { plattaImage = await _cloudinaryService.FetchImageAsync(request.PlattaUrl, ct); }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not fetch platta image — L-shape will use default proportions");
            }
        }

        // Step 1: Analyze exterior (+ optional platta) image → visual/material analysis
        _logger.LogInformation("Step 1: Analyzing exterior image...");
        GeneratedPrompt generatedPrompt;
        try
        {
            generatedPrompt = await _promptService.AnalyzeImagesAsync(
                exteriorImage, plattaImage, dummy, request.ImagenPrompt, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Step 1 failed");
            return StatusCode(StatusCodes.Status502BadGateway,
                new { error = $"Bildanalys (steg 1) misslyckades: {ex.Message}" });
        }

        // Normalize for determinism, then inject the user's locked house shape.
        var normalizedPrompt = GeneratedPrompt.Normalize(generatedPrompt);
        normalizedPrompt.SelectedHouseShape = request.HouseShape.ToLowerInvariant();
        _logger.LogInformation(
            "Step 1 complete. Style: {Style}, Shape locked: {Shape}",
            normalizedPrompt.ArchitecturalStyle, normalizedPrompt.SelectedHouseShape);

        // Step 1b: Pure mapping — no LLM call.
        var geometry = _geometryBuilder.Build(normalizedPrompt);
        _logger.LogInformation(
            "Geometry built: {W}×{D} m, {Floors} floors, footprint={FP}",
            geometry.Building.WidthM, geometry.Building.DepthM,
            geometry.Building.Floors, geometry.Building.Footprint);

        // Step 2: Generate Three.js scene (mesh-based model).
        _logger.LogInformation("Step 2: Generating Three.js scene...");
        House3DModel model;
        try
        {
            model = await _generationService.GenerateModelAsync(
                [exteriorImage, dummy, dummy], normalizedPrompt,
                request.ExteriorUrl, "", "", ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Step 2 failed");
            return StatusCode(StatusCodes.Status502BadGateway,
                new { error = $"3D-scengenerering (steg 2) misslyckades: {ex.Message}" });
        }

        var response = new House3DResponse { Model = model, Geometry = geometry };
        _cache.Set(cacheKey, response, CacheTtl);
        _logger.LogInformation(
            "Pipeline complete. ModelHash: {Hash}. Cached for 24 h.", model.ModelHash);

        return Ok(response);
    }

    private static string? ValidateRequest(GenerateHouse3DRequest request)
    {
        const string cloudinaryPrefix = "https://res.cloudinary.com/";

        if (string.IsNullOrWhiteSpace(request.ExteriorUrl) ||
            !request.ExteriorUrl.StartsWith(cloudinaryPrefix, StringComparison.OrdinalIgnoreCase))
            return "exteriorUrl måste börja med https://res.cloudinary.com/";

        if (!ValidShapes.Contains(request.HouseShape?.ToLowerInvariant() ?? ""))
            return "houseShape måste vara: rectangle, square, lshape eller ushape";

        return null;
    }

    private static string ComputeCacheKey(string exteriorUrl, string houseShape)
    {
        var hashBytes = SHA256.HashData(
            Encoding.UTF8.GetBytes(exteriorUrl + "|" + houseShape.ToLowerInvariant()));
        return "house3d_" + Convert.ToHexString(hashBytes);
    }
}

public class GenerateHouse3DRequest
{
    /// <summary>Cloudinary URL for the exterior image. Required.</summary>
    public string ExteriorUrl  { get; set; } = "";
    /// <summary>Optional — no longer sent to Claude. Kept for backward compatibility.</summary>
    public string PlattaUrl    { get; set; } = "";
    /// <summary>Optional — no longer sent to Claude. Kept for backward compatibility.</summary>
    public string FloorPlanUrl { get; set; } = "";
    /// <summary>User-chosen house shape. Locked — never overridden by image analysis.</summary>
    public string HouseShape   { get; set; } = "rectangle";
    /// <summary>The Imagen prompt used to generate the concept image. Helps Claude correct material/style when the image deviates from the description.</summary>
    public string ImagenPrompt { get; set; } = "";
}

public class House3DResponse
{
    /// <summary>Mesh-based scene (raw geometry + materials for direct Three.js rendering).</summary>
    public House3DModel          Model    { get; set; } = null!;
    /// <summary>Architectural spec for SceneBuilder/House3DViewer rendering with PBR textures and CSG windows.</summary>
    public HouseGeometry3DResult Geometry { get; set; } = null!;
}
