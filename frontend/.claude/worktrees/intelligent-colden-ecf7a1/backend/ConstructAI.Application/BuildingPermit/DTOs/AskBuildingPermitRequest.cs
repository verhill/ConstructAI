namespace ConstructAI.Application.BuildingPermit.DTOs;

/// <summary>
/// Inkommande fråga till bygglovschatboten.
/// </summary>
public sealed record AskBuildingPermitRequest(
    string Question,
    string? Municipality);
