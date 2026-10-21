using ConstructAI.Domain.Enums;

namespace ConstructAI.Application.BuildingPermit.DTOs;

/// <summary>
/// Begäran om att indexera ett textdokument till kunskapsbasen.
/// </summary>
public sealed record IngestKnowledgeRequest(
    KnowledgeSourceType SourceType,
    string SourceReference,
    string? Municipality,
    string Content);
