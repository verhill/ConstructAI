using ConstructAI.Application.BuildingPermit.DTOs;
using ConstructAI.Application.BuildingPermit.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace ConstructAI.Api.BuildingPermit;

/// <summary>
/// Exponerar bygglovschatboten via REST API.
/// POST /api/buildingpermit/ask — ställ en fråga om bygglov eller detaljplaner.
/// </summary>
[ApiController]
[Route("api/buildingpermit")]
public sealed class BuildingPermitController : ControllerBase
{
    private readonly IBuildingPermitService _service;

    public BuildingPermitController(IBuildingPermitService service)
    {
        _service = service;
    }

    /// <summary>
    /// Besvarar en fråga om bygglov eller detaljplaner via RAG + Claude.
    /// </summary>
    /// <param name="request">Fråga och valfri kommunbegränsning.</param>
    /// <param name="ct">Avbokningstoken.</param>
    /// <returns>Svar med källreferenser och ansvarsfriskrivning.</returns>
    [HttpPost("ask")]
    [ProducesResponseType(typeof(BuildingPermitAnswerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Ask(
        [FromBody] AskBuildingPermitRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
            return BadRequest(new { error = "Fältet 'question' får inte vara tomt." });

        var result = await _service.AskAsync(request, ct);
        return Ok(result);
    }
}
