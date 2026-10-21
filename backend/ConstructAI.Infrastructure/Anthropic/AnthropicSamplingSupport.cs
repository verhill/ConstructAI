using System.Text.RegularExpressions;

namespace ConstructAI.Infrastructure.Anthropic;

/// <summary>
/// Avgör om en Anthropic-modell accepterar samplingparametrar.
/// temperature/top_p/top_k togs bort ur API:et fr.o.m. claude-opus-4-7;
/// alla senare modeller (claude-opus-4-8, claude-fable-5, claude-mythos-5, ...)
/// svarar 400 invalid_request_error om de skickas.
/// </summary>
public static class AnthropicSamplingSupport
{
    public static bool SupportsSamplingParams(string model)
    {
        var m = model.ToLowerInvariant();

        // Claude 5-familjen (Fable/Mythos) har inga samplingparametrar.
        if (m.Contains("fable") || m.Contains("mythos"))
            return false;

        // Opus ≥ 4.7 avvisar temperature/top_p/top_k.
        var opus = Regex.Match(m, @"opus-(\d+)-(\d+)");
        if (opus.Success)
        {
            var major = int.Parse(opus.Groups[1].Value);
            var minor = int.Parse(opus.Groups[2].Value);
            return major < 4 || (major == 4 && minor < 7);
        }

        // Sonnet/Haiku 4.x accepterar fortfarande temperature (men inte ihop med top_p).
        return true;
    }
}
