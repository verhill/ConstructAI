namespace ConstructAI.Application.BuildingPermit.DTOs;

/// <summary>
/// Referens till en källa som användes i svaret.
/// </summary>
public sealed record KnowledgeSourceDto(
    string SourceType,
    string SourceReference,
    string? Municipality);
