namespace ConstructAI.Application.BuildingPermit.Interfaces;

/// <summary>
/// Abstraherar kommunikation med en LLM för bygglovsrelaterade frågor.
/// Implementeras av ClaudeBuildingPermitProvider i Infrastructure-lagret.
/// </summary>
public interface IBuildingPermitChatProvider
{
    /// <summary>
    /// Ställer en bygglovsfråga till LLM:en med angiven kontext.
    /// Systemprompten hanteras internt av providern.
    /// </summary>
    /// <param name="userQuestion">Användarens fråga på svenska.</param>
    /// <param name="context">Sammansatt kontextsträng med källreferenser.</param>
    /// <param name="ct">Avbokningstoken.</param>
    /// <returns>LLM:ens svar på svenska.</returns>
    Task<string> AskAsync(string userQuestion, string context, CancellationToken ct = default);
}
