using ConstructAI.Api.Models;
using ConstructAI.Api.Models.FloorPlan;
using ConstructAI.Api.Services;
using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Models.FloorPlan;
using ConstructAI.Application.Models.Image;
using ConstructAI.Application.Prompt;
using ConstructAI.Infrastructure.Persistence;
using ConstructAI.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace ConstructAI.Api.Controllers;

[ApiController]
[Route("api/design")]
public class DesignController : ControllerBase
{
    private readonly PromptBuilder _promptBuilder;
    private readonly IImageGenerationService _imageService;
    private readonly ConstructAIDbContext _db;
    private readonly IImageStore _imageStore;
    private readonly IFloorPlanGenerationService _floorPlanService;
    private readonly I3DModelGenerationService _model3dService;

    public DesignController(
        PromptBuilder promptBuilder,
        IImageGenerationService imageService,
        ConstructAIDbContext db,
        IImageStore imageStore,
        IFloorPlanGenerationService floorPlanService,
        I3DModelGenerationService model3dService)
    {
        _promptBuilder = promptBuilder;
        _imageService = imageService;
        _db = db;
        _imageStore = imageStore;
        _floorPlanService = floorPlanService;
        _model3dService = model3dService;
    }

    [HttpPost("concept-image")]
    [ProducesResponseType(typeof(GenerateConceptImageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GenerateConceptImage(
        [FromBody] GenerateConceptImageRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.UserPrompt) || request.UserPrompt.Trim().Length < 10)
            return BadRequest(new { error = "userPrompt måste vara minst 10 tecken." });

        var preset = string.IsNullOrWhiteSpace(request.Preset) ? "scandi" : request.Preset.Trim();
        var size = _promptBuilder.NormalizeSize(request.Size);
        var requestedShapeKey = request.HouseShapeKey ?? request.HouseShape;
        var houseShapeKey = _promptBuilder.NormalizeHouseShapeKey(requestedShapeKey);
        var providedShapeImageUrl = NormalizeShapeImageUrl(request.ShapeImageUrl);

        if (!string.IsNullOrWhiteSpace(requestedShapeKey) && houseShapeKey is null)
            return BadRequest(new { error = "houseShapeKey måste vara rectangle, square, lshape eller ushape." });

        var shapeImageUrl = providedShapeImageUrl ?? _promptBuilder.GetShapeImageUrl(houseShapeKey);

        if (!string.IsNullOrWhiteSpace(request.ShapeImageUrl) && providedShapeImageUrl is null)
            return BadRequest(new { error = "shapeImageUrl måste vara en giltig https-bildlänk." });

        var finalPrompt = _promptBuilder.BuildConceptPrompt(
            request.UserPrompt,
            preset,
            houseShapeKey,
            hasShapeReference: !string.IsNullOrWhiteSpace(shapeImageUrl),
            shapeImageUrl: shapeImageUrl);
        ConceptImageGenerationResult imageResult;
        try
        {
            imageResult = await _imageService.GenerateConceptImageAsync(
                finalPrompt, size, ct, shapeImageUrl: shapeImageUrl);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("503"))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "Bildgenerering är tillfälligt otillgänglig. Försök igen om en stund.",
                retryable = true
            });
        }

        var conceptId = Guid.NewGuid();
        var seed = StableSeed(conceptId.ToString("N"));

        var (secureUrl, publicId) = await _imageStore.UploadDataUrlAsync(
            imageResult.ImageDataUrl,
            folder: "constructai/concepts",
            ct);

        var concept = new ConceptEntity
        {
            Id = conceptId,
            Prompt = finalPrompt,
            Preset = preset,
            Seed = seed,
            ImageUrl = secureUrl,
            ImagePublicId = publicId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        _db.Concepts.Add(concept);
        await _db.SaveChangesAsync(ct);

        // Returnera metadata (inkl publicId)
        var response = new
        {
            conceptId = concept.Id.ToString("n"),
            conceptPublicId = concept.PublicId,
            imageUrl = secureUrl,
            imagePublicId = concept.ImagePublicId,
            prompt = imageResult.OriginalPrompt,
            imagePromptUsed = imageResult.PromptUsedForImage,
            refinedPrompt = imageResult.RefinedPrompt,
            imageDebug = imageResult.Debug
        };

        return Ok(response);
    }

    [HttpPost("{conceptRef}/floorplan")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(FloorPlanSvgResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GenerateFloorPlan(
        string conceptRef,
        [FromBody] GenerateFloorPlanRequest request,
        CancellationToken ct)
    {
        var normalizedShapeKey = _promptBuilder.NormalizeHouseShapeKey(request.HouseShapeKey);
        if (!string.IsNullOrWhiteSpace(request.HouseShapeKey) && normalizedShapeKey is null)
            return BadRequest(new { error = "houseShapeKey måste vara rectangle, square, lshape eller ushape." });

        var concept = await ResolveConceptAsync(conceptRef, ct);
        if (concept is null)
            return NotFound(new { error = $"Unknown conceptRef: {conceptRef}" });

        if (string.IsNullOrWhiteSpace(concept.ImageUrl))
            return BadRequest(new { error = "Concept saknar ImageUrl och kan därför inte generera planlösning." });

        // ✅ Claude genererar SVG-planlösning utifrån husformbilden + user input
        var svgResult = await _floorPlanService.GenerateFromShapeAsync(
            shapeKey: normalizedShapeKey,
            shapeImageUrl: request.ShapeImageUrl,
            conceptImageUrl: concept.ImageUrl,
            conceptPublicId: concept.PublicId,
            seed: concept.Seed,
            userPrompt: request.UserPrompt,
            floors: request.Floors,
            targetAreaM2: request.TargetAreaM2,
            ct: ct);

        var planJson = JsonSerializer.Serialize(svgResult, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        });

        var floorPlan = new FloorPlanEntity
        {
            Id = Guid.NewGuid(),
            ConceptId = concept.Id,
            PlanJson = planJson,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        _db.FloorPlans.Add(floorPlan);
        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            conceptPublicId = concept.PublicId,
            floorPlanPublicId = floorPlan.PublicId,
            floorPlanId = floorPlan.Id.ToString("n"),
            svgFloors = svgResult.Floors,
            roomData = svgResult.RoomData,
            layoutMeta = svgResult.LayoutMeta
        });
    }

    [HttpPost("floorplan/{floorPlanRef}/rotate")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(FloorPlanSpecDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RotateFloorPlan(
        string floorPlanRef,
        [FromBody] RotateFloorPlanRequest request,
        CancellationToken ct)
    {
        if (!TryNormalizeClockwiseTurns(request?.Direction, request?.QuarterTurns ?? 1, out var cwTurns, out var error))
            return BadRequest(new { error });

        var floorPlan = await ResolveFloorPlanAsync(floorPlanRef, ct);
        if (floorPlan is null)
            return NotFound(new { error = $"Unknown floorPlanRef: {floorPlanRef}" });

        FloorPlanSpecDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<FloorPlanSpecDto>(
                floorPlan.PlanJson,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = $"Kunde inte läsa sparad planlösning: {ex.Message}" });
        }

        if (dto is null || dto.Levels is null || dto.Levels.Count == 0)
            return BadRequest(new { error = "Sparad planlösning saknar giltig spec." });

        if (cwTurns != 0)
        {
            FloorPlanTransformService.RotateClockwise(dto, cwTurns);
            floorPlan.PlanJson = JsonSerializer.Serialize(dto, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = false
            });

            await _db.SaveChangesAsync(ct);
        }

        return Ok(new
        {
            conceptPublicId = floorPlan.Concept.PublicId,
            floorPlanPublicId = floorPlan.PublicId,
            floorPlanId = floorPlan.Id.ToString("n"),
            spec = dto
        });
    }

    [HttpPost("{conceptRef}/model3d")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Generate3DModel(
        string conceptRef,
        [FromBody] Generate3DModelRequest request,
        CancellationToken ct)
    {
        var concept = await ResolveConceptAsync(conceptRef, ct);
        if (concept is null)
            return NotFound(new { error = $"Unknown conceptRef: {conceptRef}" });

        if (string.IsNullOrWhiteSpace(concept.ImageUrl))
            return BadRequest(new { error = "Concept saknar ImageUrl." });

        var normalizedShapeKey = _promptBuilder.NormalizeHouseShapeKey(request.HouseShapeKey) ?? "rectangle";
        var floors = request.Floors is > 0 ? request.Floors.Value : 2;

        var geometry = await _model3dService.GenerateHouseGeometryAsync(
            concept.ImageUrl,
            normalizedShapeKey,
            floors,
            request.ShapeImageUrl,
            ct);

        return Ok(geometry);
    }

    private async Task<ConceptEntity?> ResolveConceptAsync(string conceptRef, CancellationToken ct)
    {
        // 1) Om det är en siffra: tolka som PublicId
        if (long.TryParse(conceptRef, out var publicId))
        {
            return await _db.Concepts.FirstOrDefaultAsync(x => x.PublicId == publicId, ct);
        }

        // 2) Annars: tolka som Guid (acceptera både "N" och "D")
        if (!Guid.TryParse(conceptRef, out var guid))
            return null;

        return await _db.Concepts.FirstOrDefaultAsync(x => x.Id == guid, ct);
    }

    private async Task<FloorPlanEntity?> ResolveFloorPlanAsync(string floorPlanRef, CancellationToken ct)
    {
        if (long.TryParse(floorPlanRef, out var publicId))
        {
            return await _db.FloorPlans
                .Include(x => x.Concept)
                .FirstOrDefaultAsync(x => x.PublicId == publicId, ct);
        }

        if (!Guid.TryParse(floorPlanRef, out var guid))
            return null;

        return await _db.FloorPlans
            .Include(x => x.Concept)
            .FirstOrDefaultAsync(x => x.Id == guid, ct);
    }

    private static bool TryNormalizeClockwiseTurns(
        string? direction,
        int quarterTurns,
        out int clockwiseTurns,
        out string? error)
    {
        clockwiseTurns = 0;
        error = null;

        var dir = (direction ?? "cw").Trim().ToLowerInvariant();
        var isCw = dir is "" or "cw" or "clockwise" or "right";
        var isCcw = dir is "ccw" or "counterclockwise" or "left";
        if (!isCw && !isCcw)
        {
            error = "direction måste vara 'cw' eller 'ccw'.";
            return false;
        }

        if (quarterTurns == 0)
        {
            clockwiseTurns = 0;
            return true;
        }

        var steps = Math.Abs(quarterTurns) % 4;
        if (steps == 0)
        {
            clockwiseTurns = 0;
            return true;
        }

        var cw = isCw;
        if (quarterTurns < 0)
            cw = !cw;

        clockwiseTurns = cw ? steps : (4 - steps) % 4;
        return true;
    }

    private static int StableSeed(string input)
    {
        unchecked
        {
            int h = 17;
            foreach (var ch in input)
                h = h * 31 + ch;
            return h == 0 ? 1337 : h;
        }
    }

    private static string? NormalizeShapeImageUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
            return null;

        if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri))
            return null;

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return null;

        return uri.ToString();
    }
}
