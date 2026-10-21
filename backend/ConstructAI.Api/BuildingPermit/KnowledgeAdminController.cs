using ConstructAI.Application.BuildingPermit.DTOs;
using ConstructAI.Application.BuildingPermit.Services;
using ConstructAI.Api.BuildingPermit.Seed;
using ConstructAI.Application.BuildingPermit.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace ConstructAI.Api.BuildingPermit;

/// <summary>
/// Admin-endpoint för att indexera lagtextavsnitt och detaljplanutdrag
/// till kunskapsbasen, samt övervaka embedding-providern.
///
/// POST /api/admin/knowledge/ingest       — lägg till nytt textdokument.
/// POST /api/admin/knowledge/seed         — seeda kunskapsbasen med PBL/BBR.
/// POST /api/admin/knowledge/refresh-law  — hämta och indexera från riksdagen.se.
/// GET  /api/admin/knowledge/health       — hälsokontroll av embedding-providern.
/// </summary>
[ApiController]
[Route("api/admin/knowledge")]
public sealed class KnowledgeAdminController : ControllerBase
{
    private readonly IBuildingPermitService  _service;
    private readonly IEmbeddingProvider      _embeddingProvider;
    private readonly BuildingPermitSeeder    _seeder;
    private readonly LawIngestionService     _lawIngestionService;
    private readonly IWebHostEnvironment     _env;

    public KnowledgeAdminController(
        IBuildingPermitService  service,
        IEmbeddingProvider      embeddingProvider,
        BuildingPermitSeeder    seeder,
        LawIngestionService     lawIngestionService,
        IWebHostEnvironment     env)
    {
        _service             = service;
        _embeddingProvider   = embeddingProvider;
        _seeder              = seeder;
        _lawIngestionService = lawIngestionService;
        _env                 = env;
    }

    /// <summary>
    /// Indexerar ett textdokument till kunskapsbasen.
    /// Texten chunkas automatiskt (~800 tokens per chunk med overlap)
    /// och embedding genereras per chunk.
    /// </summary>
    /// <param name="request">Källtyp, referens, valfri kommun och textinnehåll.</param>
    /// <param name="ct">Avbokningstoken.</param>
    [HttpPost("ingest")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Ingest(
        [FromBody] IngestKnowledgeRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Content))
            return BadRequest(new { error = "Fältet 'content' får inte vara tomt." });

        if (string.IsNullOrWhiteSpace(request.SourceReference))
            return BadRequest(new { error = "Fältet 'sourceReference' får inte vara tomt." });

        await _service.IngestAsync(request, ct);
        return Ok(new { message = "Dokumentet har indexerats." });
    }

    /// <summary>
    /// Seedar kunskapsbasen med PBL 9 kap., utvalda BBR-avsnitt och
    /// allmänna bygglovsöversikter. Hoppar över om data redan finns,
    /// om inte <paramref name="force"/> är true.
    /// </summary>
    /// <param name="force">Om true: seeda även om databasen redan innehåller chunks.</param>
    /// <param name="ct">Avbokningstoken.</param>
    [HttpPost("seed")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Seed(
        [FromQuery] bool force = false,
        CancellationToken ct = default)
    {
        var result = await _seeder.SeedAsync(force, ct);

        return Ok(new
        {
            totalSeeded   = result.TotalSeeded,
            totalTokens   = result.TotalTokens,
            elapsedMs     = result.ElapsedMs,
            skipped       = result.Skipped,
            totalAvailable = BuildingPermitSeeder.TotalAvailableItems
        });
    }

    /// <summary>
    /// Hämtar gällande lagtext direkt från riksdagens öppna API och indexerar den.
    /// Ersätter befintliga PBL-chunks för angiven SFS och kapitel om clearExisting=true.
    ///
    /// Endast tillgänglig i Development-miljö (404 i andra miljöer).
    /// </summary>
    /// <param name="sfs">SFS-nummer, t.ex. "2010:900" (PBL).</param>
    /// <param name="chapter">Kapitelnummer att indexera (default: 9).</param>
    /// <param name="clearExisting">Rensa befintliga chunks för kapitlet innan ny indexering.</param>
    /// <param name="ct">Avbokningstoken.</param>
    [HttpPost("refresh-law")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RefreshLaw(
        [FromQuery] string  sfs           = "2010:900",
        [FromQuery] int     chapter       = 9,
        [FromQuery] bool    clearExisting = true,
        CancellationToken   ct            = default)
    {
        if (!_env.IsDevelopment())
            return NotFound();

        RefreshResult result;
        try
        {
            result = await _lawIngestionService.RefreshAsync(sfs, chapter, clearExisting, ct);
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { error = ex.Message });
        }

        return Ok(new
        {
            sfsNumber            = result.SfsNumber,
            lawVersion           = result.LawVersion,
            validFrom            = result.ValidFrom,
            sourceUrl            = result.SourceUrl,
            chapter              = result.Chapter,
            totalParagraphsFound = result.TotalParagraphsFound,
            totalSeeded          = result.TotalSeeded,
            totalFailed          = result.TotalFailed,
            totalTokens          = result.TotalTokens,
            elapsedMs            = result.ElapsedMs,
            clearedBeforeRefresh = result.ClearedBeforeRefresh
        });
    }

    /// <summary>
    /// Kontrollerar att embedding-providern är nåbar och returnerar
    /// latens, vektordimensioner och tokenförbrukning för ett testanrop.
    /// Returnerar HTTP 503 om API:et inte svarar.
    /// </summary>
    [HttpGet("health")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Health(CancellationToken ct)
    {
        var result = await _embeddingProvider.CheckConnectivityAsync(ct);

        var body = new
        {
            embeddingProvider  = result.ProviderName,
            model              = result.Model,
            apiReachable       = result.ApiReachable,
            expectedDimensions = result.ExpectedDimensions,
            actualDimensions   = result.ActualDimensions,
            latencyMs          = result.LatencyMs,
            tokensUsed         = result.TokensUsed,
            error              = result.ErrorMessage
        };

        return result.ApiReachable
            ? Ok(body)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, body);
    }
}
