using ConstructAI.Domain.Enums;

namespace ConstructAI.Api.BuildingPermit.Seed;

/// <summary>
/// Representerar ett enskilt kunskapselement att indexera i kunskapsbasen.
/// Används av seed-klasser för att transportera statisk lagtext till BuildingPermitSeeder.
/// </summary>
public sealed record KnowledgeSeedItem(
    KnowledgeSourceType SourceType,
    string SourceReference,
    string? Municipality,
    string Content);
