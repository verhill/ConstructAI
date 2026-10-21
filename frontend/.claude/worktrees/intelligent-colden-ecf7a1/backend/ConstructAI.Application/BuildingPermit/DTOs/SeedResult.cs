namespace ConstructAI.Application.BuildingPermit.DTOs;

/// <summary>
/// Resultat från en seednings-körning av kunskapsbasen.
/// </summary>
public sealed record SeedResult(
    /// <summary>Antal seed-items som indexerades (paragraf-nivå).</summary>
    int TotalSeeded,

    /// <summary>
    /// Total tokenförbrukning under seedningen.
    /// Rapporteras som 0 om providern inte exponerar tokens per anrop.
    /// Exakta värden finns i Serilog-loggen under [Voyage]-prefix.
    /// </summary>
    int TotalTokens,

    /// <summary>Total tid för hela seednings-operationen i millisekunder.</summary>
    long ElapsedMs,

    /// <summary>Sant om seedningen hoppades över (databasen redan ifylld och force=false).</summary>
    bool Skipped);
