namespace ConstructAI.Application.BuildingPermit.DTOs;

/// <summary>
/// Svar från bygglovschatboten med källreferenser och ansvarsfriskrivning.
/// </summary>
public sealed record BuildingPermitAnswerDto(
    string Answer,
    IReadOnlyList<KnowledgeSourceDto> Sources,
    string Disclaimer);
