using ConstructAI.Api.Models;
using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Prompt;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ConstructAI.Api.Controllers;

[ApiController]
[Route("api/design")]
public class DesignController : ControllerBase
{
    private readonly PromptBuilder _promptBuilder;
    private readonly IImageGenerationService _imageService;

    public DesignController(PromptBuilder promptBuilder, IImageGenerationService imageService)
    {
        _promptBuilder = promptBuilder;
        _imageService = imageService;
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

        var finalPrompt = _promptBuilder.BuildConceptPrompt(request.UserPrompt, preset);
        var imageDataUrl = await _imageService.GenerateConceptImageAsync(finalPrompt, size, ct);

        return Ok(new GenerateConceptImageResponse(imageDataUrl, finalPrompt));
    }
}
