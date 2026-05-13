namespace ConstructAI.Application.BuildingPermit.DTOs;

/// <summary>
/// Resultat från en riksdagen-baserad lagtext-uppdatering av kunskapsbasen.
/// </summary>
public sealed record RefreshResult(
    /// <summary>SFS-nummer som uppdaterades, t.ex. "2010:900".</summary>
    string SfsNumber,

    /// <summary>Senaste ändrings-SFS hittad i dokumentet, t.ex. "SFS 2025:974".</summary>
    string LawVersion,

    /// <summary>Ikraftträdandedatum (null om det inte kunnat fastställas).</summary>
    DateTimeOffset? ValidFrom,

    /// <summary>URL till källdokumentet på riksdagen.se.</summary>
    string SourceUrl,

    /// <summary>Kapitelnummer som indexerades.</summary>
    int Chapter,

    /// <summary>Antal paragrafer som hittades i kapitlet.</summary>
    int TotalParagraphsFound,

    /// <summary>Antal chunks som lyckades indexeras.</summary>
    int TotalSeeded,

    /// <summary>Antal paragrafer som misslyckades.</summary>
    int TotalFailed,

    /// <summary>Total tokenförbrukning (0 om ej spårad per batch).</summary>
    int TotalTokens,

    /// <summary>Total tid i millisekunder för hela operationen.</summary>
    long ElapsedMs,

    /// <summary>Antal chunks som raderades innan ny indexering (om clearExisting=true).</summary>
    int ClearedBeforeRefresh);
