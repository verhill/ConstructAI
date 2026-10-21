namespace ConstructAI.Application.BuildingPermit.Interfaces;

/// <summary>
/// Abstraherar hämtning av lagtext från en extern källa (t.ex. riksdagen.se).
/// Implementationer ansvarar för nätverkskommunikation och parsing.
/// </summary>
public interface ILawSourceProvider
{
    /// <summary>
    /// Hämtar gällande lagtext för angivet SFS-nummer och valfritt kapitel.
    /// </summary>
    /// <param name="sfsNumber">SFS-nummer på formatet "YYYY:NNN", t.ex. "2010:900".</param>
    /// <param name="chapter">Kapitelnummer att filtrera till. Null returnerar alla kapitel.</param>
    /// <param name="ct">Avbokningstoken.</param>
    /// <returns>Strukturerat lagdokument med paragrafer.</returns>
    /// <exception cref="InvalidOperationException">Om källan inte kan nås eller svarar med fel.</exception>
    Task<LawDocument> FetchAsync(
        string sfsNumber,
        int? chapter = null,
        CancellationToken ct = default);
}

/// <summary>
/// Representerar ett hämtat lagdokument med metadata och parsade paragrafer.
/// </summary>
/// <param name="SfsNumber">SFS-nummer, t.ex. "2010:900".</param>
/// <param name="Title">Lagens titel, t.ex. "Plan- och bygglag (2010:900)".</param>
/// <param name="LatestAmendment">Senaste ändrings-SFS, t.ex. "SFS 2025:974".</param>
/// <param name="ValidFrom">Ikraftträdandedatum för senaste version (kan vara null).</param>
/// <param name="SourceUrl">URL till källdokumentet.</param>
/// <param name="Paragraphs">Lista med parsade paragrafer.</param>
public record LawDocument(
    string SfsNumber,
    string Title,
    string LatestAmendment,
    DateTimeOffset? ValidFrom,
    string SourceUrl,
    IReadOnlyList<LawParagraph> Paragraphs);

/// <summary>
/// Representerar en enskild paragraf i ett lagdokument.
/// </summary>
/// <param name="ChapterNumber">Kapitelnummer som sträng, t.ex. "9".</param>
/// <param name="ParagraphNumber">Paragrafnummer inklusive §-tecken, t.ex. "3 §" eller "2 a §".</param>
/// <param name="Heading">Underrubrik som gäller för paragrafen (kan vara tom sträng).</param>
/// <param name="Content">Paragrafens fullständiga text, utan versionsmarkering.</param>
/// <param name="SourceReference">Formaterad källreferens, t.ex. "PBL 9 kap. 3 §".</param>
/// <param name="LastAmendment">
/// SFS-beteckning för senaste ändring av just denna paragraf, t.ex. "SFS 2025:974".
/// Null om paragrafen saknar versionsmarkering.
/// </param>
public record LawParagraph(
    string ChapterNumber,
    string ParagraphNumber,
    string Heading,
    string Content,
    string SourceReference,
    string? LastAmendment);
