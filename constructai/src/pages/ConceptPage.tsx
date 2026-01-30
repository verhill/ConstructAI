import { useMemo, useState } from "react";
import { Link } from "react-router-dom";

type PresetKey = "modern" | "scandi" | "minimal" | "classic";

const PRESETS: Record<PresetKey, { label: string }> = {
  modern: { label: "Modern" },
  scandi: { label: "Skandinavisk" },
  minimal: { label: "Minimalistisk" },
  classic: { label: "Klassisk" },
};

type ImageSize = "1024x1024" | "1536x1024" | "1024x1536";

function buildPromptPreview(userPrompt: string, preset: PresetKey) {
  // Bara för "debug preview" i UI – backend bygger sin egen finalPrompt
  const presetText = preset === "modern"
    ? "Modern villa, clean lines, large windows, contemporary materials."
    : preset === "scandi"
      ? "Scandinavian modern, light facade, natural wood accents, minimal detailing."
      : preset === "minimal"
        ? "Minimalist architecture, simple volumes, restrained palette, sharp geometry."
        : "Classic villa proportions, balanced facade, traditional details, warm materials.";

  return [
    "Create a high-quality exterior concept render of a single-family house.",
    "3/4 front view, eye-level camera, daytime soft lighting, neutral surroundings.",
    "No people, no cars, no text, no watermark.",
    "Focus on clear building massing, roof shape, and openings.",
    "",
    `Design brief: ${userPrompt.trim()}`,
    `Architectural cues: ${presetText}`,
  ].join("\n");
}

type GenerateConceptResponse = {
  imageDataUrl: string;
  finalPrompt: string;
};

export default function ConceptPage() {
  const [preset, setPreset] = useState<PresetKey>("scandi");
  const [prompt, setPrompt] = useState("");
  const [size, setSize] = useState<ImageSize>("1024x1024");

  const [imageDataUrl, setImageDataUrl] = useState<string | null>(null);
  const [serverPrompt, setServerPrompt] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const debugPrompt = useMemo(() => buildPromptPreview(prompt, preset), [prompt, preset]);

  async function generate() {
    try {
      setLoading(true);
      setError(null);
      setImageDataUrl(null);
      setServerPrompt(null);

      const res = await fetch("http://localhost:5162/api/design/concept-image", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          userPrompt: prompt,
          preset,
          size,
        }),
      });

      const text = await res.text();
      if (!res.ok) throw new Error(`HTTP ${res.status}: ${text}`);

      const json = JSON.parse(text) as GenerateConceptResponse;

      setImageDataUrl(json.imageDataUrl);
      setServerPrompt(json.finalPrompt);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="min-h-screen bg-slate-950 text-slate-100">
      <header className="sticky top-0 z-20 border-b border-white/10 bg-slate-950/70 backdrop-blur">
        <div className="mx-auto flex w-full max-w-6xl items-center justify-between px-6 py-4">
          <div className="flex items-center gap-3">
            <div className="grid h-10 w-10 place-items-center rounded-xl border border-white/10 bg-white/5">
              <span className="text-sm font-extrabold tracking-tight">CA</span>
            </div>
            <div className="leading-tight">
              <div className="text-sm font-semibold">ConstructAI</div>
              <div className="text-xs text-slate-400">Generera huskoncept</div>
            </div>
          </div>

          <Link
            to="/"
            className="rounded-xl border border-white/10 bg-white/5 px-4 py-2 text-sm font-semibold text-slate-200 hover:bg-white/10"
          >
            Till startsidan
          </Link>
        </div>
      </header>

      <main className="mx-auto w-full max-w-6xl px-6 py-10">
        <div className="grid gap-6 lg:grid-cols-2">
          {/* Controls */}
          <section className="rounded-3xl border border-white/10 bg-white/5 p-6">
            <h1 className="text-2xl font-extrabold tracking-tight text-white">Generera huskoncept</h1>
            <p className="mt-2 text-sm text-slate-300">
              Skriv en beskrivning av huset. Vi genererar en konceptbild som hjälper dig innan 3D-modelleringen.
            </p>

            <div className="mt-6 grid gap-4">
              <div>
                <label className="text-xs font-semibold text-slate-400">Stil (preset)</label>
                <div className="mt-2 flex flex-wrap gap-2">
                  {(Object.keys(PRESETS) as PresetKey[]).map((key) => {
                    const active = preset === key;
                    return (
                      <button
                        key={key}
                        type="button"
                        onClick={() => setPreset(key)}
                        className={[
                          "rounded-full border px-3 py-1 text-xs font-semibold",
                          active
                            ? "border-emerald-400/30 bg-emerald-400/10 text-emerald-200"
                            : "border-white/10 bg-white/5 text-slate-300 hover:bg-white/10",
                        ].join(" ")}
                      >
                        {PRESETS[key].label}
                      </button>
                    );
                  })}
                </div>
              </div>

              <div>
                <label className="text-xs font-semibold text-slate-400">Beskrivning</label>
                <textarea
                  value={prompt}
                  onChange={(e) => setPrompt(e.target.value)}
                  rows={6}
                  placeholder="Ex: 2 våningar, 12x8m, sadeltak, stor balkong på framsidan, stora fönster..."
                  className="mt-2 w-full rounded-2xl border border-white/10 bg-slate-950/40 p-4 text-sm text-slate-100 outline-none"
                />
                <div className="mt-2 text-xs text-slate-400">
                  Tips: skriv mått, våningar, taktyp och valfria önskemål (balkong, garage, stora fönster).
                </div>
              </div>

              <div>
                <label className="text-xs font-semibold text-slate-400">Bildformat</label>
                <select
                  value={size}
                  onChange={(e) => setSize(e.target.value as ImageSize)}
                  className="mt-2 w-full rounded-2xl border border-white/10 bg-slate-950/40 p-3 text-sm text-slate-100 outline-none"
                >
                  <option value="1024x1024">Kvadrat (1024×1024)</option>
                  <option value="1536x1024">Landskap (1536×1024)</option>
                  <option value="1024x1536">Porträtt (1024×1536)</option>
                </select>
              </div>

              <div className="flex flex-wrap items-center gap-3">
                <button
                  type="button"
                  onClick={generate}
                  disabled={loading || prompt.trim().length < 10}
                  className="inline-flex items-center justify-center rounded-xl bg-white px-5 py-3 text-sm font-bold text-slate-950 hover:bg-slate-200 disabled:opacity-50"
                >
                  {loading ? "Genererar..." : "Generera bild"}
                </button>

                {error && <div className="text-sm text-red-300">{error}</div>}
              </div>

              <details className="rounded-2xl border border-white/10 bg-slate-950/30 p-4">
                <summary className="cursor-pointer text-sm font-semibold text-slate-200">
                  Visa prompt (UI preview) + serverns finalPrompt (debug)
                </summary>
                <div className="mt-3 grid gap-3">
                  <div>
                    <div className="text-xs font-semibold text-slate-400">UI preview</div>
                    <pre className="mt-1 whitespace-pre-wrap text-xs text-slate-300">{debugPrompt}</pre>
                  </div>
                  <div>
                    <div className="text-xs font-semibold text-slate-400">Server finalPrompt</div>
                    <pre className="mt-1 whitespace-pre-wrap text-xs text-slate-300">
                      {serverPrompt ?? "—"}
                    </pre>
                  </div>
                </div>
              </details>
            </div>
          </section>

          {/* Preview */}
          <section className="rounded-3xl border border-white/10 bg-white/5 p-6">
            <div className="flex items-center justify-between">
              <h2 className="text-sm font-bold text-white">Förhandsvisning</h2>
              <span className="text-xs text-slate-400">Konceptbild</span>
            </div>

            <div className="mt-4 overflow-hidden rounded-2xl border border-white/10 bg-slate-950/40">
              {!imageDataUrl && (
                <div className="grid h-[420px] place-items-center p-6 text-center">
                  <div>
                    <div className="text-sm font-semibold text-slate-200">Ingen bild ännu</div>
                    <div className="mt-1 text-xs text-slate-400">
                      Skriv en beskrivning och klicka “Generera bild”.
                    </div>
                  </div>
                </div>
              )}

              {imageDataUrl && <img src={imageDataUrl} alt="Huskoncept" className="w-full" />}
            </div>

            <div className="mt-4 text-xs text-slate-400">
              Nästa steg: tolka bilden → HouseSpec → deterministisk 3D.
            </div>
          </section>
        </div>
      </main>
    </div>
  );
}
