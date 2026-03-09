using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Models.House3D;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace ConstructAI.Api.Controllers;

[ApiController]
[Route("api/house3d")]
public class House3DController : ControllerBase
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(24);

    private readonly ICloudinaryImageService _cloudinaryService;
    private readonly IClaude3DPromptService  _promptService;
    private readonly IClaude3DGenerationService _generationService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<House3DController> _logger;

    public House3DController(
        ICloudinaryImageService cloudinaryService,
        IClaude3DPromptService promptService,
        IClaude3DGenerationService generationService,
        IMemoryCache cache,
        ILogger<House3DController> logger)
    {
        _cloudinaryService  = cloudinaryService;
        _promptService      = promptService;
        _generationService  = generationService;
        _cache              = cache;
        _logger             = logger;
    }

    /// <summary>
    /// Generates a complete Three.js 3D house model from three Cloudinary image URLs.
    /// Results are cached for 24 hours using a deterministic cache key.
    /// </summary>
    [HttpPost("generate")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(House3DModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Generate(
        [FromBody] GenerateHouse3DRequest request,
        CancellationToken ct)
    {
        // 1. Validate all URLs are from Cloudinary
        var validationError = ValidateUrls(request);
        if (validationError is not null)
            return BadRequest(new { error = validationError });

        var cacheKey = ComputeCacheKey(request.ExteriorUrl, request.PlattaUrl, request.FloorPlanUrl);

        // 2. Cache check
        if (_cache.TryGetValue(cacheKey, out House3DModel? cached) && cached is not null)
        {
            _logger.LogInformation("Cache hit for key {CacheKey}", cacheKey);
            return Ok(cached);
        }

        _logger.LogInformation("Cache miss — starting full pipeline for key {CacheKey}", cacheKey);

        // 3. Fetch all three images in parallel
        _logger.LogInformation("Fetching images in parallel...");
        CloudinaryImage[] images;
        try
        {
            images = await Task.WhenAll(
                _cloudinaryService.FetchImageAsync(request.ExteriorUrl, ct),
                _cloudinaryService.FetchImageAsync(request.PlattaUrl, ct),
                _cloudinaryService.FetchImageAsync(request.FloorPlanUrl, ct));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch images from Cloudinary");
            return BadRequest(new { error = $"Kunde inte hämta bilder från Cloudinary: {ex.Message}" });
        }

        // 4. Step 1: Image analysis → GeneratedPrompt
        _logger.LogInformation("Step 1: Analyzing images...");
        GeneratedPrompt generatedPrompt;
        try
        {
            generatedPrompt = await _promptService.AnalyzeImagesAsync(
                images, request.ExteriorUrl, request.PlattaUrl, request.FloorPlanUrl, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Step 1 failed");
            return StatusCode(StatusCodes.Status502BadGateway,
                new { error = $"Bildanalys (steg 1) misslyckades: {ex.Message}" });
        }

        // Normalize before step 2 for determinism
        var normalizedPrompt = GeneratedPrompt.Normalize(generatedPrompt);
        _logger.LogInformation("Step 1 complete. Style: {Style}", normalizedPrompt.ArchitecturalStyle);

        // 5. Step 2: Images + prompt → House3DModel
        _logger.LogInformation("Step 2: Generating Three.js scene...");
        House3DModel model;
        try
        {
            model = await _generationService.GenerateModelAsync(
                images, normalizedPrompt,
                request.ExteriorUrl, request.PlattaUrl, request.FloorPlanUrl, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Step 2 failed");
            return StatusCode(StatusCodes.Status502BadGateway,
                new { error = $"3D-scengenerering (steg 2) misslyckades: {ex.Message}" });
        }

        // 6. Cache result
        _cache.Set(cacheKey, model, CacheTtl);
        _logger.LogInformation(
            "Pipeline complete. ModelHash: {Hash}. Cached for 24 h.",
            model.ModelHash);

        return Ok(model);
    }

    private static string? ValidateUrls(GenerateHouse3DRequest request)
    {
        const string cloudinaryPrefix = "https://res.cloudinary.com/";

        if (string.IsNullOrWhiteSpace(request.ExteriorUrl) ||
            !request.ExteriorUrl.StartsWith(cloudinaryPrefix, StringComparison.OrdinalIgnoreCase))
            return "exteriorUrl måste börja med https://res.cloudinary.com/";

        if (string.IsNullOrWhiteSpace(request.PlattaUrl) ||
            !request.PlattaUrl.StartsWith(cloudinaryPrefix, StringComparison.OrdinalIgnoreCase))
            return "plattaUrl måste börja med https://res.cloudinary.com/";

        if (string.IsNullOrWhiteSpace(request.FloorPlanUrl) ||
            !request.FloorPlanUrl.StartsWith(cloudinaryPrefix, StringComparison.OrdinalIgnoreCase))
            return "floorPlanUrl måste börja med https://res.cloudinary.com/";

        return null;
    }

    private static string ComputeCacheKey(string exteriorUrl, string plattaUrl, string floorPlanUrl)
    {
        var hashBytes = SHA256.HashData(
            Encoding.UTF8.GetBytes(exteriorUrl + "|" + plattaUrl + "|" + floorPlanUrl));
        return "house3d_" + Convert.ToHexString(hashBytes);
    }
}

public class GenerateHouse3DRequest
{
    public string ExteriorUrl  { get; set; } = "";
    public string PlattaUrl    { get; set; } = "";
    public string FloorPlanUrl { get; set; } = "";
}
