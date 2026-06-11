import { useMemo, useState, lazy, Suspense, Component, useRef } from "react";
import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { motion, useReducedMotion } from "framer-motion";

import type { FloorSvgLayoutMeta, FloorSvgLevel, FloorSvgRoomPanel } from "../domain/floorplan/floorPlanSvg";
import FloorPlanPrompt from "../components/floorplan/floorPlanPrompt";
import FloorPlanViewer from "../components/floorplan/floorPlanViewer";
import type { HouseGeometry3D } from "../domain/model3d/houseGeometry";

// Lazy-load 3D viewer – Three.js is large and should not block initial page load
const House3DViewer = lazy(() => import("../components/model3d/House3DViewer"));

// Simple error boundary for 3D viewer
class Viewer3DErrorBoundary extends Component<
  { children: ReactNode },
  { hasError: boolean; message: string }
> {
  constructor(props: { children: ReactNode }) {
    super(props);
    this.state = { hasError: false, message: "" };
  }
  static getDerivedStateFromError(error: unknown) {
    return { hasError: true, message: error instanceof Error ? error.message : String(error) };
  }
  render() {
    if (this.state.hasError) {
      return (
        <div className="border border-clay/40 bg-clay/[0.05] px-4 py-3 text-sm text-clay-deep font-grotesk">
          3D-viewern kunde inte laddas: {this.state.message}
        </div>
      );
    }
    return this.props.children;
  }
}

type PresetKey = "modern" | "scandi" | "minimal" | "classic";
type HouseShapeKey = "rectangle" | "square" | "lshape" | "ushape";

const PRESETS: Record<PresetKey, { label: string; description: string }> = {
  modern: { label: "Modern", description: "Rena linjer, stora fönster" },
  scandi: { label: "Skandinavisk", description: "Ljus fasad, naturliga material" },
  minimal: { label: "Minimalistisk", description: "Enkla volymer, avskalad estetik" },
  classic: { label: "Klassisk", description: "Traditionella detaljer, varm karaktär" },
};

const HOUSE_SHAPES: Record<
  HouseShapeKey,
  { label: string; imageSrc: string; promptCue: string; shortHint: string; referenceImageUrl: string }
> = {
  rectangle: {
    label: "Rektangel",
    imageSrc: "https://res.cloudinary.com/dym2jcctn/image/upload/v1771185999/RectangelShape_isjj9p.png",
    promptCue: "Use a rectangular house footprint with simple straight outer walls.",
    shortHint: "Enkel lång rektangel",
    referenceImageUrl:
      "https://res.cloudinary.com/dym2jcctn/image/upload/v1771185999/RectangelShape_isjj9p.png",
  },
  square: {
    label: "Kvadrat",
    imageSrc: "https://res.cloudinary.com/dym2jcctn/image/upload/v1771186001/SquareShape_oopees.png",
    promptCue: "Use a compact square-like house footprint with balanced proportions.",
    shortHint: "Kompakt kvadratisk form",
    referenceImageUrl:
      "https://res.cloudinary.com/dym2jcctn/image/upload/v1771186001/SquareShape_oopees.png",
  },
  lshape: {
    label: "L-form",
    imageSrc: "https://res.cloudinary.com/dym2jcctn/image/upload/v1771185983/Lshape_mes2e1.png",
    promptCue: "Use an L-shaped house footprint with a clear offset wing.",
    shortHint: "Vinkelhus / offset wing",
    referenceImageUrl: "https://res.cloudinary.com/dym2jcctn/image/upload/v1771185983/Lshape_mes2e1.png",
  },
  ushape: {
    label: "U-form",
    imageSrc: "https://res.cloudinary.com/dym2jcctn/image/upload/v1771843346/UpdateU_qk1r69.png",
    promptCue: "Use a U-shaped house footprint framing a courtyard-like opening.",
    shortHint: "U-form med innergård",
    referenceImageUrl: "https://res.cloudinary.com/dym2jcctn/image/upload/v1771843346/UpdateU_qk1r69.png",
  },
};

type ImageSize = "1024x1024" | "1536x1024" | "1024x1536";

const IMAGE_SIZES: { value: ImageSize; label: string; ratio: string; aspectClass: string }[] = [
  { value: "1024x1024", label: "Kvadrat", ratio: "1:1", aspectClass: "aspect-square" },
  { value: "1536x1024", label: "Landskap", ratio: "3:2", aspectClass: "aspect-[3/2]" },
  { value: "1024x1536", label: "Porträtt", ratio: "2:3", aspectClass: "aspect-[2/3]" },
];

function buildPromptPreview(userPrompt: string, preset: PresetKey, houseShape: HouseShapeKey | null) {
  const presetText =
    preset === "modern"
      ? "Modern villa, clean lines, large windows, contemporary materials."
      : preset === "scandi"
        ? "Scandinavian modern, light facade, natural wood accents, minimal detailing."
        : preset === "minimal"
          ? "Minimalist architecture, simple volumes, restrained palette, sharp geometry."
          : "Classic villa proportions, balanced facade, traditional details, warm materials.";

  const shapeText = houseShape ? HOUSE_SHAPES[houseShape].promptCue : "No footprint selected yet.";
  const shapeRefText = houseShape
    ? `Reference silhouette image URL: ${HOUSE_SHAPES[houseShape].referenceImageUrl}`
    : "Reference silhouette image URL: (none)";

  return [
    "Create a high-quality exterior concept render of a single-family house.",
    "3/4 front view, eye-level camera, daytime soft lighting, neutral surroundings.",
    "No people, no cars, no text, no watermark.",
    "Focus on clear building massing, roof shape, and openings.",
    "",
    `Design brief: ${userPrompt.trim()}`,
    `Architectural cues: ${presetText}`,
    `Footprint cue: ${shapeText}`,
    shapeRefText,
  ].join("\n");
}

type GenerateConceptResponse = {
  conceptId: string;
  conceptPublicId: number;
  imageUrl: string;
  imagePublicId?: string;
  prompt: string;
  imagePromptUsed?: string;
  refinedPrompt?: string | null;
  imageDebug?: {
    promptRefinerEnabled: boolean;
    promptRefinerApplied: boolean;
    promptRefinerModel?: string | null;
    promptRefinerError?: string | null;
    footprintVisionEnabled: boolean;
    footprintVisionApplied: boolean;
    footprintVisionModel?: string | null;
    footprintVisionError?: string | null;
    footprintAnalysisJson?: string | null;
  } | null;
};

type GenerateFloorPlanResponse = {
  conceptPublicId: number;
  floorPlanPublicId: number;
  floorPlanId: string;
  svgFloors: FloorSvgLevel[];
  roomData?: Record<string, FloorSvgRoomPanel>;
  layoutMeta?: FloorSvgLayoutMeta | null;
};

/* ── Editorial helpers (mirrors HomePage) ───────────────────────────────── */
const EASE = [0.16, 1, 0.3, 1] as const;

const GRAIN =
  "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='140' height='140'%3E%3Cfilter id='n'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='0.9' numOctaves='3' stitchTiles='stitch'/%3E%3C/filter%3E%3Crect width='100%25' height='100%25' filter='url(%23n)'/%3E%3C/svg%3E";

function Kicker({ children, tone = "clay" }: { children: ReactNode; tone?: "clay" | "olive" | "ink" }) {
  const cls =
    tone === "olive"
      ? "text-[oklch(0.45_0.07_95)]"
      : tone === "ink"
        ? "text-ink"
        : "text-clay-deep";
  return (
    <div className={`font-grotesk text-[11px] font-semibold uppercase tracking-[0.22em] ${cls}`}>
      {children}
    </div>
  );
}

function Reveal({
  children,
  delay = 0,
  className,
}: {
  children: ReactNode;
  delay?: number;
  className?: string;
}) {
  const reduce = useReducedMotion();
  return (
    <motion.div
      className={className}
      initial={reduce ? { opacity: 0 } : { opacity: 0, y: 16 }}
      whileInView={reduce ? { opacity: 1 } : { opacity: 1, y: 0 }}
      viewport={{ once: true, margin: "-80px" }}
      transition={{ duration: 0.6, delay, ease: EASE }}
    >
      {children}
    </motion.div>
  );
}

function StepNumber({ n, tone = "clay" }: { n: string; tone?: "clay" | "olive" | "ink" }) {
  const cls =
    tone === "olive"
      ? "text-[oklch(0.45_0.07_95)]/[0.18]"
      : tone === "ink"
        ? "text-ink/[0.10]"
        : "text-clay-deep/[0.18]";
  return (
    <div
      className={`font-display text-[clamp(3.6rem,7vw,5.6rem)] leading-none ${cls}`}
      style={{ letterSpacing: "-0.03em" }}
      aria-hidden="true"
    >
      {n}
    </div>
  );
}

function ArrowSm({ className = "" }: { className?: string }) {
  return (
    <svg viewBox="0 0 24 24" fill="none" className={className} aria-hidden="true">
      <path
        d="M4 12h14M12 5.5 18.5 12 12 18.5"
        stroke="currentColor"
        strokeWidth={1.6}
        strokeLinecap="round"
        strokeLinejoin="round"
      />
    </svg>
  );
}

function Spinner({ tone = "clay", className = "h-5 w-5" }: { tone?: "clay" | "olive" | "ink"; className?: string }) {
  const stroke =
    tone === "olive"
      ? "oklch(0.45 0.07 95)"
      : tone === "ink"
        ? "oklch(0.23 0.014 60)"
        : "oklch(0.47 0.115 45)";
  return (
    <svg viewBox="0 0 24 24" fill="none" className={`animate-spin ${className}`} aria-hidden="true">
      <circle cx="12" cy="12" r="9" stroke={stroke} strokeOpacity="0.18" strokeWidth="2" />
      <path d="M21 12a9 9 0 0 0-9-9" stroke={stroke} strokeWidth="2" strokeLinecap="round" />
    </svg>
  );
}

function ContextCard({
  imageUrl,
  chips,
  label,
}: {
  imageUrl: string;
  chips: (string | null)[];
  label: string;
}) {
  return (
    <div className="mt-8 border-t border-line pt-6">
      <div className="font-grotesk text-[10px] font-semibold uppercase tracking-[0.22em] text-faint">
        {label}
      </div>
      <div className="mt-3 flex gap-4">
        <div className="h-24 w-24 shrink-0 overflow-hidden border border-line bg-sand/60">
          <img src={imageUrl} alt="" className="h-full w-full object-cover" loading="lazy" />
        </div>
        <div className="flex flex-1 flex-wrap content-start gap-1.5">
          {chips.filter((c): c is string => !!c).map((c) => (
            <span
              key={c}
              className="border border-line bg-canvas px-2 py-0.5 font-grotesk text-[11px] text-ink-soft"
            >
              {c}
            </span>
          ))}
        </div>
      </div>
    </div>
  );
}

export default function ConceptPage() {
  const [preset, setPreset] = useState<PresetKey>("scandi");
  const [prompt, setPrompt] = useState("");
  const [selectedHouseShape, setSelectedHouseShape] = useState<HouseShapeKey | null>(null);
  const [size, setSize] = useState<ImageSize>("1024x1024");

  const [conceptRef, setConceptRef] = useState<number | null>(null);
  const [imageUrl, setImageUrl] = useState<string | null>(null);
  const [serverPrompt, setServerPrompt] = useState<string | null>(null);
  const [serverImagePromptUsed, setServerImagePromptUsed] = useState<string | null>(null);
  const [serverRefinedPrompt, setServerRefinedPrompt] = useState<string | null>(null);
  const [serverImageDebug, setServerImageDebug] = useState<GenerateConceptResponse["imageDebug"]>(null);

  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [planLoading, setPlanLoading] = useState(false);
  const [planError, setPlanError] = useState<string | null>(null);
  const [floorPlanSvg, setFloorPlanSvg] = useState<FloorSvgLevel[] | null>(null);
  const [floorPlanRoomData, setFloorPlanRoomData] = useState<Record<string, FloorSvgRoomPanel> | null>(null);
  const [floorPlanLayoutMeta, setFloorPlanLayoutMeta] = useState<FloorSvgLayoutMeta | null>(null);
  const [svgRotation, setSvgRotation] = useState<number>(0);

  const [model3dData, setModel3dData] = useState<HouseGeometry3D | null>(null);
  const [model3dLoading, setModel3dLoading] = useState(false);
  const [model3dError, setModel3dError] = useState<string | null>(null);

  const conceptSectionRef = useRef<HTMLDivElement | null>(null);

  const debugPrompt = useMemo(
    () => buildPromptPreview(prompt, preset, selectedHouseShape),
    [prompt, preset, selectedHouseShape],
  );

  const canGenerate = !loading && prompt.trim().length >= 10 && !!selectedHouseShape;
  const activeSize = IMAGE_SIZES.find((s) => s.value === size)!;

  async function generate() {
    try {
      setLoading(true);
      setError(null);

      if (!selectedHouseShape) throw new Error("Välj en husform innan du genererar bilden.");

      setConceptRef(null);
      setImageUrl(null);
      setServerPrompt(null);
      setServerImagePromptUsed(null);
      setServerRefinedPrompt(null);
      setServerImageDebug(null);
      setFloorPlanSvg(null);
      setFloorPlanRoomData(null);
      setFloorPlanLayoutMeta(null);
      setSvgRotation(0);
      setPlanError(null);
      setModel3dData(null);
      setModel3dError(null);

      const res = await fetch("http://localhost:5162/api/design/concept-image", {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify({
          userPrompt: prompt,
          preset,
          size,
          houseShapeKey: selectedHouseShape,
          shapeImageUrl: selectedHouseShape ? HOUSE_SHAPES[selectedHouseShape].referenceImageUrl : null,
        }),
      });

      if (!res.ok) {
        const text = await res.text();
        throw new Error(`HTTP ${res.status}: ${text}`);
      }

      const json = (await res.json()) as GenerateConceptResponse;
      setConceptRef(json.conceptPublicId);
      setImageUrl(json.imageUrl);
      setServerPrompt(json.prompt);
      setServerImagePromptUsed(json.imagePromptUsed ?? null);
      setServerRefinedPrompt(json.refinedPrompt ?? null);
      setServerImageDebug(json.imageDebug ?? null);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setLoading(false);
    }
  }

  async function generateFloorPlan(args: { userPrompt: string; floors: number | null; targetAreaM2: number | null }) {
    try {
      setPlanLoading(true);
      setPlanError(null);
      setSvgRotation(0);
      if (!selectedHouseShape) throw new Error("Saknar husform. Generera en bild först.");
      if (!conceptRef) throw new Error("Saknar conceptPublicId. Generera en bild först.");

      const res = await fetch(`http://localhost:5162/api/design/${conceptRef}/floorplan`, {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify({
          userPrompt: args.userPrompt?.trim() || null,
          floors: args.floors ?? null,
          targetAreaM2: args.targetAreaM2 ?? null,
          houseShapeKey: selectedHouseShape,
          shapeImageUrl: selectedHouseShape ? HOUSE_SHAPES[selectedHouseShape].referenceImageUrl : null,
        }),
      });

      if (!res.ok) {
        const text = await res.text();
        throw new Error(`HTTP ${res.status}: ${text}`);
      }

      const data = (await res.json()) as GenerateFloorPlanResponse;
      setFloorPlanSvg(data.svgFloors ?? null);
      setFloorPlanRoomData(data.roomData ?? null);
      setFloorPlanLayoutMeta(data.layoutMeta ?? null);
      setSvgRotation(0);
    } catch (e) {
      setPlanError(e instanceof Error ? e.message : String(e));
    } finally {
      setPlanLoading(false);
    }
  }

  async function generate3DModel() {
    try {
      setModel3dLoading(true);
      setModel3dError(null);
      if (!conceptRef) throw new Error("Saknar conceptRef. Generera en bild först.");
      if (!selectedHouseShape) throw new Error("Saknar husform.");

      const floors = floorPlanLayoutMeta?.subtitle?.match(/(\d+)\s*våning/i)?.[1]
        ? parseInt(floorPlanLayoutMeta.subtitle.match(/(\d+)\s*våning/i)![1])
        : 2;

      const res = await fetch(`http://localhost:5162/api/design/${conceptRef}/model3d`, {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify({
          houseShapeKey: selectedHouseShape,
          floors,
          shapeImageUrl: selectedHouseShape ? HOUSE_SHAPES[selectedHouseShape].referenceImageUrl : null,
        }),
      });

      if (!res.ok) {
        const text = await res.text();
        throw new Error(`HTTP ${res.status}: ${text}`);
      }

      const data = (await res.json()) as HouseGeometry3D;
      setModel3dData(data);
    } catch (e) {
      setModel3dError(e instanceof Error ? e.message : String(e));
    } finally {
      setModel3dLoading(false);
    }
  }

  /* ── Render ──────────────────────────────────────────────────────────── */
  return (
    <div className="min-h-screen bg-canvas font-grotesk text-ink antialiased selection:bg-clay/30">
      {/* Grain overlay */}
      <div
        aria-hidden="true"
        className="pointer-events-none fixed inset-0 z-40 opacity-[0.04] mix-blend-multiply"
        style={{ backgroundImage: `url("${GRAIN}")` }}
      />

      {/* ── HEADER ──────────────────────────────────────────────── */}
      <header className="sticky top-0 z-30 border-b border-line bg-canvas/95 backdrop-blur-sm">
        <div className="mx-auto flex max-w-[1480px] items-center justify-between px-6 py-5 md:px-10">
          <div className="flex items-baseline gap-3">
            <Link to="/" className="font-display text-[1.35rem] tracking-[-0.01em] text-ink">
              ConstructAI
            </Link>
            <span className="text-ink/25 select-none">/</span>
            <span className="font-grotesk text-[12px] uppercase tracking-[0.22em] text-faint">
              Generera koncept
            </span>
          </div>

          <Link
            to="/"
            className="group inline-flex items-center gap-2 border border-ink/15 bg-canvas px-4 py-2 font-grotesk text-[12px] font-semibold uppercase tracking-[0.18em] text-ink transition-colors duration-200 hover:border-clay-deep hover:text-clay-deep"
          >
            <ArrowSm className="h-3.5 w-3.5 rotate-180 transition-transform duration-300 group-hover:-translate-x-0.5" />
            Startsidan
          </Link>
        </div>
      </header>

      {/* ── HERO INTRO ──────────────────────────────────────────── */}
      <section className="mx-auto max-w-[1480px] px-6 pt-16 pb-10 md:px-10 md:pt-24 md:pb-14">
        <Reveal>
          <Kicker>AI-driven design</Kicker>
        </Reveal>
        <Reveal delay={0.05}>
          <h1
            className="mt-5 font-display text-[clamp(2.5rem,5.4vw,4.4rem)] leading-[1.02] text-ink"
            style={{ letterSpacing: "-0.02em" }}
          >
            Generera <span className="italic text-clay-deep">ditt</span> huskoncept
          </h1>
        </Reveal>
        <Reveal delay={0.1}>
          <p className="mt-6 max-w-xl font-grotesk text-[1.05rem] leading-[1.65] text-ink-soft">
            Välj husform och stil, beskriv ditt hus — sedan tar AI över. Konceptbild, planlösning och 3D-modell, i ett enda redaktionellt flöde.
          </p>
        </Reveal>
      </section>

      {/* ── KONTROLLER (Steg 01-rad) ─────────────────────────────── */}
      <section className="border-t border-line">
        <div className="mx-auto max-w-[1480px] px-6 py-12 md:px-10 md:py-16">
          <div className="grid grid-cols-1 gap-10 lg:grid-cols-[0.72fr_1.28fr] lg:gap-24 xl:gap-32">
            {/* Vänster: rubrik + husform */}
            <div>
              <Reveal>
                <StepNumber n="01" tone="clay" />
              </Reveal>
              <Reveal delay={0.05}>
                <Kicker>Koncept</Kicker>
              </Reveal>
              <Reveal delay={0.1}>
                <h2
                  className="mt-3 font-display text-[clamp(1.7rem,2.6vw,2.3rem)] leading-[1.1] text-ink"
                  style={{ letterSpacing: "-0.015em" }}
                >
                  Forma <span className="italic text-clay-deep">grunden</span> till huset
                </h2>
              </Reveal>
              <Reveal delay={0.15}>
                <p className="mt-5 max-w-md font-grotesk text-[15px] leading-[1.6] text-ink-soft">
                  Husform och arkitekturstil avgör massan och karaktären. Beskrivningen ger AI:n detaljerna — mått, våningar, taktyp, ljus och materialönskemål.
                </p>
              </Reveal>

              {/* Husform — visuell ankarvälja, parad med rubriken */}
              <Reveal delay={0.2} className="mt-10">
                <div className="mb-4 flex items-end justify-between">
                  <Kicker>Husform</Kicker>
                  {!selectedHouseShape && (
                    <span className="font-grotesk text-[11px] text-clay-deep">Välj en form</span>
                  )}
                </div>
                <div className="grid grid-cols-2 gap-3">
                  {(Object.keys(HOUSE_SHAPES) as HouseShapeKey[]).map((key) => {
                    const shape = HOUSE_SHAPES[key];
                    const active = selectedHouseShape === key;
                    return (
                      <button
                        key={key}
                        type="button"
                        onClick={() => setSelectedHouseShape(key)}
                        aria-pressed={active}
                        className={[
                          "group relative overflow-hidden border text-left transition-all duration-200",
                          active
                            ? "border-clay-deep bg-clay/[0.06] shadow-panel-sm"
                            : "border-line bg-paper hover:border-ink/30",
                        ].join(" ")}
                      >
                        <div className="h-[96px] w-full overflow-hidden bg-sand/60">
                          <img
                            src={shape.imageSrc}
                            alt={`Husform: ${shape.label}`}
                            className="h-full w-full object-contain p-3 transition-transform duration-300 group-hover:scale-105"
                            loading="lazy"
                          />
                        </div>
                        <div className="px-3 py-2.5">
                          <div
                            className={`font-display text-[15px] leading-tight ${active ? "text-clay-deep" : "text-ink"}`}
                          >
                            {shape.label}
                          </div>
                          <div className="mt-0.5 font-grotesk text-[11px] text-faint">{shape.shortHint}</div>
                        </div>
                      </button>
                    );
                  })}
                </div>
              </Reveal>
            </div>

            {/* Höger: kontroller */}
            <Reveal delay={0.1} className="space-y-10">
              {/* Arkitekturstil */}
              <div>
                <div className="mb-4">
                  <Kicker>Arkitekturstil</Kicker>
                </div>
                <div className="grid grid-cols-2 gap-3">
                  {(Object.keys(PRESETS) as PresetKey[]).map((key) => {
                    const active = preset === key;
                    return (
                      <button
                        key={key}
                        type="button"
                        onClick={() => setPreset(key)}
                        className={[
                          "border px-4 py-3 text-left transition-all duration-200",
                          active
                            ? "border-clay-deep bg-clay/[0.06]"
                            : "border-line bg-paper hover:border-ink/30",
                        ].join(" ")}
                      >
                        <div
                          className={`font-display text-[15px] leading-tight ${active ? "text-clay-deep" : "text-ink"}`}
                        >
                          {PRESETS[key].label}
                        </div>
                        <div className="mt-0.5 font-grotesk text-[11px] text-faint">
                          {PRESETS[key].description}
                        </div>
                      </button>
                    );
                  })}
                </div>
              </div>

              {/* Beskriv huset */}
              <div>
                <div className="mb-4">
                  <Kicker>Beskriv huset</Kicker>
                </div>
                <textarea
                  value={prompt}
                  onChange={(e) => setPrompt(e.target.value)}
                  rows={5}
                  placeholder="Ex: 2 våningar, 12×8m, sadeltak, stor balkong på framsidan, stora fönster mot söder…"
                  className="w-full resize-none border border-line bg-paper p-4 font-grotesk text-[14px] leading-[1.55] text-ink placeholder:text-faint outline-none transition-colors duration-200 focus:border-clay-deep"
                />
                <div className="mt-2 flex items-center justify-between">
                  <span className="font-grotesk text-[11px] text-faint">
                    Mått · våningar · taktyp · önskemål
                  </span>
                  <span
                    className={`font-grotesk text-[11px] tabular-nums ${prompt.trim().length < 10 ? "text-clay-deep" : "text-faint"}`}
                  >
                    {prompt.length} tecken
                  </span>
                </div>
              </div>

              {/* Bildformat */}
              <div>
                <div className="mb-4">
                  <Kicker>Bildformat</Kicker>
                </div>
                <div className="grid grid-cols-3 gap-3">
                  {IMAGE_SIZES.map((opt) => {
                    const active = size === opt.value;
                    return (
                      <button
                        key={opt.value}
                        type="button"
                        onClick={() => setSize(opt.value)}
                        className={[
                          "border px-3 py-3 text-center transition-all duration-200",
                          active
                            ? "border-clay-deep bg-clay/[0.06] text-clay-deep"
                            : "border-line bg-paper text-ink hover:border-ink/30",
                        ].join(" ")}
                      >
                        <div className="font-display text-[14px] leading-tight">{opt.label}</div>
                        <div className="mt-0.5 font-grotesk text-[10px] text-faint">{opt.ratio}</div>
                      </button>
                    );
                  })}
                </div>
              </div>

              {/* Generera CTA */}
              <div className="pt-2">
                <button
                  type="button"
                  onClick={generate}
                  disabled={!canGenerate}
                  className="group inline-flex w-full items-center justify-center gap-2.5 bg-ink px-7 py-4 font-grotesk text-[13px] font-semibold uppercase tracking-[0.2em] text-canvas transition-colors duration-200 hover:bg-clay-deep disabled:cursor-not-allowed disabled:bg-ink/40 sm:w-auto"
                >
                  {loading ? (
                    <>
                      <Spinner tone="ink" className="h-4 w-4" />
                      <span>Genererar konceptbild…</span>
                    </>
                  ) : (
                    <>
                      <span>Generera konceptbild</span>
                      <ArrowSm className="h-4 w-4 transition-transform duration-300 group-hover:translate-x-1" />
                    </>
                  )}
                </button>
                {error && (
                  <div className="mt-4 border border-clay/40 bg-clay/[0.06] px-4 py-3 font-grotesk text-[13px] text-clay-deep">
                    {error}
                  </div>
                )}
              </div>
            </Reveal>
          </div>
        </div>
      </section>

      {/* ── KONCEPTBILD ───────────────────────────────────────── */}
      <section ref={conceptSectionRef} className="border-t border-line bg-sand/30">
        <div className="mx-auto max-w-[1480px] px-6 py-16 md:px-10 md:py-20">
          <div className="grid grid-cols-1 gap-10 lg:grid-cols-[0.72fr_1.28fr] lg:gap-24 xl:gap-32">
            <div className="lg:sticky lg:top-28 lg:self-start">
              <Reveal>
                <StepNumber n="02" tone="clay" />
              </Reveal>
              <Reveal delay={0.05}>
                <Kicker>Konceptbild</Kicker>
              </Reveal>
              <Reveal delay={0.1}>
                <h2
                  className="mt-3 font-display text-[clamp(1.7rem,2.6vw,2.3rem)] leading-[1.1] text-ink"
                  style={{ letterSpacing: "-0.015em" }}
                >
                  En <span className="italic text-clay-deep">exteriörvision</span> på 30 sekunder
                </h2>
              </Reveal>
              <Reveal delay={0.15}>
                <p className="mt-5 max-w-md font-grotesk text-[15px] leading-[1.6] text-ink-soft">
                  Renderingen visar massa, taklinje och fasaduttryck. Använd den som referens för planlösning och 3D-modell i nästa steg.
                </p>
              </Reveal>
              {imageUrl && (
                <Reveal delay={0.2}>
                  <a
                    href={imageUrl}
                    target="_blank"
                    rel="noreferrer"
                    className="mt-6 inline-flex items-center gap-2 border border-ink/15 bg-canvas px-4 py-2 font-grotesk text-[12px] font-semibold uppercase tracking-[0.18em] text-ink transition-colors duration-200 hover:border-clay-deep hover:text-clay-deep"
                  >
                    Öppna original
                    <ArrowSm className="h-3.5 w-3.5 -rotate-45" />
                  </a>
                </Reveal>
              )}
            </div>

            <Reveal delay={0.1}>
              <div className="overflow-hidden border border-line bg-canvas shadow-panel">
                {loading ? (
                  <div className="relative flex min-h-[360px] items-center justify-center bg-sand/50">
                    <div className="flex flex-col items-center gap-5 px-8 text-center">
                      <Spinner tone="clay" className="h-9 w-9" />
                      <div>
                        <div className="font-display text-[18px] text-ink">AI genererar din konceptbild</div>
                        <div className="mt-1 font-grotesk text-[12px] text-faint">Vanligtvis 15–30 sekunder</div>
                      </div>
                    </div>
                  </div>
                ) : imageUrl ? (
                  <div className="relative">
                    <img src={imageUrl} alt="Huskoncept" className="w-full object-cover max-h-[560px]" />
                    <div className="border-t border-line bg-canvas px-5 py-4">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="inline-flex items-center gap-1.5 font-grotesk text-[11px] uppercase tracking-[0.18em] text-clay-deep">
                          <span className="h-1.5 w-1.5 rounded-full bg-clay-deep" />
                          Genererad
                        </span>
                        <span className="text-ink/20">·</span>
                        <span className="border border-line bg-paper px-2.5 py-0.5 font-grotesk text-[11px] text-ink-soft">
                          {PRESETS[preset].label}
                        </span>
                        {selectedHouseShape && (
                          <span className="border border-line bg-paper px-2.5 py-0.5 font-grotesk text-[11px] text-ink-soft">
                            {HOUSE_SHAPES[selectedHouseShape].label}
                          </span>
                        )}
                        <span className="border border-line bg-paper px-2.5 py-0.5 font-mono text-[11px] text-ink-soft">
                          {activeSize.ratio}
                        </span>
                      </div>
                    </div>
                  </div>
                ) : (
                  <div className="flex flex-col items-center justify-center gap-6 px-8 py-24 text-center">
                    <div className="font-display text-[22px] italic text-ink-soft">
                      Ingen bild genererad <span className="not-italic">—</span> ännu
                    </div>
                    <p className="max-w-xs font-grotesk text-[13px] leading-[1.6] text-faint">
                      Konfigurera ditt hus ovan och tryck på <span className="text-ink-soft">Generera konceptbild</span>.
                    </p>
                    <div className="mt-2 flex items-center gap-3 font-grotesk text-[11px] uppercase tracking-[0.2em] text-faint">
                      <span>Husform</span>
                      <ArrowSm className="h-3 w-3" />
                      <span>Stil</span>
                      <ArrowSm className="h-3 w-3" />
                      <span>Beskrivning</span>
                    </div>
                  </div>
                )}
              </div>
            </Reveal>
          </div>
        </div>
      </section>

      {/* ── PLANLÖSNING ───────────────────────────────────────── */}
      <section className="border-t border-line">
        <div className="mx-auto max-w-[1480px] px-6 py-16 md:px-10 md:py-20">
          <div className="grid grid-cols-1 gap-10 lg:grid-cols-[0.72fr_1.28fr] lg:gap-24 xl:gap-32">
            <div className="lg:sticky lg:top-28 lg:self-start">
              <Reveal>
                <StepNumber n="03" tone="olive" />
              </Reveal>
              <Reveal delay={0.05}>
                <Kicker tone="olive">Planlösning</Kicker>
              </Reveal>
              <Reveal delay={0.1}>
                <h2
                  className="mt-3 font-display text-[clamp(1.7rem,2.6vw,2.3rem)] leading-[1.1] text-ink"
                  style={{ letterSpacing: "-0.015em" }}
                >
                  Rum, mått och <span className="italic text-[oklch(0.45_0.07_95)]">flöde</span>
                </h2>
              </Reveal>
              <Reveal delay={0.15}>
                <p className="mt-5 max-w-md font-grotesk text-[15px] leading-[1.6] text-ink-soft">
                  En interaktiv planlösning härledd från konceptet. Rotera, läs av rumsdata och se ytor — eller justera prompten för en ny variant.
                </p>
              </Reveal>
              {conceptRef && floorPlanSvg && floorPlanSvg.length > 0 && (
                <Reveal delay={0.2}>
                  <div className="mt-6 flex items-center gap-2">
                    <button
                      type="button"
                      onClick={() => setSvgRotation((r) => (r - 90 + 360) % 360)}
                      className="inline-flex items-center gap-1.5 border border-ink/15 bg-canvas px-3 py-2 font-grotesk text-[11px] font-semibold uppercase tracking-[0.18em] text-ink transition-colors duration-200 hover:border-[oklch(0.45_0.07_95)] hover:text-[oklch(0.45_0.07_95)]"
                      title="Rotera vänster"
                    >
                      <ArrowSm className="h-3 w-3 rotate-180" />
                      Rotera
                    </button>
                    <button
                      type="button"
                      onClick={() => setSvgRotation((r) => (r + 90) % 360)}
                      className="inline-flex items-center gap-1.5 border border-ink/15 bg-canvas px-3 py-2 font-grotesk text-[11px] font-semibold uppercase tracking-[0.18em] text-ink transition-colors duration-200 hover:border-[oklch(0.45_0.07_95)] hover:text-[oklch(0.45_0.07_95)]"
                      title="Rotera höger"
                    >
                      Rotera
                      <ArrowSm className="h-3 w-3" />
                    </button>
                  </div>
                </Reveal>
              )}

              {imageUrl && (
                <Reveal delay={0.25}>
                  <ContextCard
                    imageUrl={imageUrl}
                    chips={[
                      PRESETS[preset].label,
                      selectedHouseShape ? HOUSE_SHAPES[selectedHouseShape].label : null,
                      activeSize.ratio,
                    ]}
                    label="Baserat på konceptet"
                  />
                </Reveal>
              )}
            </div>

            <Reveal delay={0.1}>
              {conceptRef ? (
                <div className="space-y-6 border border-line bg-canvas p-6 shadow-panel-sm md:p-8">
                  <FloorPlanPrompt
                    disabled={!conceptRef}
                    loading={planLoading}
                    error={planError}
                    onGenerate={(args) => generateFloorPlan(args)}
                  />

                  {planLoading ? (
                    <div className="flex min-h-[420px] items-center justify-center border border-line bg-sand/40">
                      <div className="flex flex-col items-center gap-4 px-8 text-center">
                        <Spinner tone="olive" className="h-9 w-9" />
                        <div className="font-display text-[18px] text-ink">AI genererar din planlösning</div>
                        <div className="font-grotesk text-[12px] text-faint">Vanligtvis 20–40 sekunder</div>
                      </div>
                    </div>
                  ) : (
                    <FloorPlanViewer
                      svgFloors={floorPlanSvg}
                      roomData={floorPlanRoomData}
                      layoutMeta={floorPlanLayoutMeta}
                      rotation={svgRotation}
                      heightPx={420}
                    />
                  )}
                </div>
              ) : (
                <div className="border border-dashed border-line bg-sand/40 p-8">
                  <div className="font-display text-[18px] italic text-ink-soft">Planlösning låses upp</div>
                  <p className="mt-2 max-w-md font-grotesk text-[13px] leading-[1.6] text-faint">
                    Generera en konceptbild först — sedan kan AI bygga en interaktiv planlösning med rumsdata, ytor och detaljer.
                  </p>
                </div>
              )}
            </Reveal>
          </div>
        </div>
      </section>

      {/* ── 3D-MODELL ─────────────────────────────────────────── */}
      <section className="border-t border-line bg-sand/30">
        <div className="mx-auto max-w-[1480px] px-6 py-16 md:px-10 md:py-20">
          <div className="grid grid-cols-1 gap-10 lg:grid-cols-[0.72fr_1.28fr] lg:gap-24 xl:gap-32">
            <div className="lg:sticky lg:top-28 lg:self-start">
              <Reveal>
                <StepNumber n="04" tone="ink" />
              </Reveal>
              <Reveal delay={0.05}>
                <Kicker tone="ink">3D-modell</Kicker>
              </Reveal>
              <Reveal delay={0.1}>
                <h2
                  className="mt-3 font-display text-[clamp(1.7rem,2.6vw,2.3rem)] leading-[1.1] text-ink"
                  style={{ letterSpacing: "-0.015em" }}
                >
                  Huset i <span className="italic">tre dimensioner</span>
                </h2>
              </Reveal>
              <Reveal delay={0.15}>
                <p className="mt-5 max-w-md font-grotesk text-[15px] leading-[1.6] text-ink-soft">
                  AI analyserar massan och bygger en interaktiv 3D-volym med tak, fasad och färgsättning härledd från konceptet.
                </p>
              </Reveal>
              {model3dData && (
                <Reveal delay={0.2}>
                  <p className="mt-6 font-grotesk text-[11px] uppercase tracking-[0.2em] text-faint">
                    Dra för att rotera · Scroll för zoom · Högerklick för pan
                  </p>
                </Reveal>
              )}

              {imageUrl && (
                <Reveal delay={0.25}>
                  <ContextCard
                    imageUrl={imageUrl}
                    chips={[
                      PRESETS[preset].label,
                      selectedHouseShape ? HOUSE_SHAPES[selectedHouseShape].label : null,
                      floorPlanLayoutMeta?.subtitle ?? null,
                    ]}
                    label="Baserat på konceptet"
                  />
                </Reveal>
              )}
            </div>

            <Reveal delay={0.1}>
              {floorPlanSvg && floorPlanSvg.length > 0 ? (
                <div className="space-y-5 border border-line bg-canvas p-6 shadow-panel-sm md:p-8">
                  {!model3dData && (
                    <button
                      type="button"
                      onClick={generate3DModel}
                      disabled={model3dLoading}
                      className="group inline-flex w-full items-center justify-center gap-2.5 bg-ink px-7 py-4 font-grotesk text-[13px] font-semibold uppercase tracking-[0.2em] text-canvas transition-colors duration-200 hover:bg-clay-deep disabled:cursor-not-allowed disabled:bg-ink/40"
                    >
                      {model3dLoading ? (
                        <>
                          <Spinner tone="ink" className="h-4 w-4" />
                          <span>Genererar 3D-modell…</span>
                        </>
                      ) : (
                        <>
                          <span>Generera 3D-modell</span>
                          <ArrowSm className="h-4 w-4 transition-transform duration-300 group-hover:translate-x-1" />
                        </>
                      )}
                    </button>
                  )}

                  {model3dLoading && (
                    <div className="flex min-h-[220px] items-center justify-center border border-line bg-sand/40">
                      <div className="flex flex-col items-center gap-4 px-8 text-center">
                        <Spinner tone="ink" className="h-8 w-8" />
                        <div className="font-display text-[17px] text-ink">AI analyserar husgeometrin</div>
                        <div className="font-grotesk text-[12px] text-faint">Vanligtvis 10–20 sekunder</div>
                      </div>
                    </div>
                  )}

                  {model3dError && (
                    <div className="border border-clay/40 bg-clay/[0.06] px-4 py-3 font-grotesk text-[13px] text-clay-deep">
                      {model3dError}
                    </div>
                  )}

                  {model3dData && !model3dLoading && (
                    <>
                      <Viewer3DErrorBoundary>
                        <Suspense
                          fallback={
                            <div className="flex h-[460px] items-center justify-center border border-line bg-sand/40 font-grotesk text-[12px] text-faint">
                              Laddar 3D-viewer…
                            </div>
                          }
                        >
                          <House3DViewer geometry={model3dData} heightPx={460} />
                        </Suspense>
                      </Viewer3DErrorBoundary>

                      <div className="flex items-center justify-between pt-1">
                        <div className="font-grotesk text-[11px] text-faint">
                          Interaktiv 3D-volym
                        </div>
                        <button
                          type="button"
                          onClick={() => {
                            setModel3dData(null);
                            setModel3dError(null);
                          }}
                          className="font-grotesk text-[11px] uppercase tracking-[0.18em] text-faint transition-colors duration-200 hover:text-clay-deep"
                        >
                          Återgenerera
                        </button>
                      </div>

                      <div className="flex flex-wrap gap-2 pt-1">
                        <span className="border border-line bg-paper px-2.5 py-1 font-grotesk text-[11px] text-ink-soft">
                          {model3dData.roof.type === "gabled"
                            ? "Sadeltak"
                            : model3dData.roof.type === "flat"
                              ? "Platt tak"
                              : model3dData.roof.type === "hip"
                                ? "Valmtak"
                                : "Pulpettak"}
                        </span>
                        <span className="border border-line bg-paper px-2.5 py-1 font-mono text-[11px] text-ink-soft">
                          {model3dData.building.widthM.toFixed(1)} × {model3dData.building.depthM.toFixed(1)} m
                        </span>
                        <span className="border border-line bg-paper px-2.5 py-1 font-grotesk text-[11px] text-ink-soft">
                          {model3dData.building.floors} vån · {model3dData.building.floorHeightM.toFixed(1)} m/vån
                        </span>
                        <span className="inline-flex items-center gap-1.5 border border-line bg-paper px-2.5 py-1 font-grotesk text-[11px] text-ink-soft">
                          <span
                            className="h-2.5 w-2.5 rounded-full border border-ink/15"
                            style={{ backgroundColor: model3dData.materials.facadeColor }}
                          />
                          Fasad
                        </span>
                        <span className="inline-flex items-center gap-1.5 border border-line bg-paper px-2.5 py-1 font-grotesk text-[11px] text-ink-soft">
                          <span
                            className="h-2.5 w-2.5 rounded-full border border-ink/15"
                            style={{ backgroundColor: model3dData.materials.roofColor }}
                          />
                          Tak
                        </span>
                        {model3dData.meta.buildYear != null && (
                          <span className="border border-line bg-paper px-2.5 py-1 font-grotesk text-[11px] text-ink-soft">
                            Byggår {model3dData.meta.buildYear}
                          </span>
                        )}
                      </div>
                    </>
                  )}
                </div>
              ) : (
                <div className="border border-dashed border-line bg-canvas p-8">
                  <div className="font-display text-[18px] italic text-ink-soft">3D-modell låses upp</div>
                  <p className="mt-2 max-w-md font-grotesk text-[13px] leading-[1.6] text-faint">
                    Generera en planlösning för att låsa upp den interaktiva 3D-modellen.
                  </p>
                </div>
              )}
            </Reveal>
          </div>
        </div>
      </section>

      {/* ── DEBUG ────────────────────────────────────────────── */}
      <section className="border-t border-line">
        <div className="mx-auto max-w-[1480px] px-6 py-12 md:px-10">
          <details className="group">
            <summary className="cursor-pointer font-grotesk text-[11px] font-semibold uppercase tracking-[0.22em] text-faint transition-colors hover:text-ink-soft select-none">
              Debug · Prompt preview
            </summary>
            <div className="mt-6 grid gap-5 lg:grid-cols-2">
              <div>
                <div className="mb-1 font-grotesk text-[10px] font-semibold uppercase tracking-[0.18em] text-faint">
                  UI preview
                </div>
                <pre className="whitespace-pre-wrap border border-line bg-paper p-3 font-mono text-[10px] leading-relaxed text-ink-soft">
                  {debugPrompt}
                </pre>
              </div>
              <div>
                <div className="mb-1 font-grotesk text-[10px] font-semibold uppercase tracking-[0.18em] text-faint">
                  Server basePrompt
                </div>
                <pre className="whitespace-pre-wrap border border-line bg-paper p-3 font-mono text-[10px] leading-relaxed text-ink-soft">
                  {serverPrompt ?? "—"}
                </pre>
              </div>
              <div>
                <div className="mb-1 font-grotesk text-[10px] font-semibold uppercase tracking-[0.18em] text-faint">
                  Refined prompt (pre gpt-image-1)
                </div>
                <pre className="whitespace-pre-wrap border border-line bg-paper p-3 font-mono text-[10px] leading-relaxed text-ink-soft">
                  {serverRefinedPrompt ?? "—"}
                </pre>
              </div>
              <div>
                <div className="mb-1 font-grotesk text-[10px] font-semibold uppercase tracking-[0.18em] text-faint">
                  Prompt sent to gpt-image-1
                </div>
                <pre className="whitespace-pre-wrap border border-line bg-paper p-3 font-mono text-[10px] leading-relaxed text-ink-soft">
                  {serverImagePromptUsed ?? "—"}
                </pre>
              </div>
              <div className="lg:col-span-2 border border-line bg-paper p-3">
                <div className="mb-1 font-grotesk text-[10px] font-semibold uppercase tracking-[0.18em] text-faint">
                  Image debug
                </div>
                <div className="font-mono text-[10px] leading-relaxed text-ink-soft">
                  refiner: {serverImageDebug?.promptRefinerEnabled ? "on" : "off"} /{" "}
                  {serverImageDebug?.promptRefinerApplied ? "applied" : "fallback"} (
                  {serverImageDebug?.promptRefinerModel ?? "—"})
                </div>
                <div className="font-mono text-[10px] leading-relaxed text-ink-soft">
                  vision: {serverImageDebug?.footprintVisionEnabled ? "on" : "off"} /{" "}
                  {serverImageDebug?.footprintVisionApplied ? "applied" : "fallback"} (
                  {serverImageDebug?.footprintVisionModel ?? "—"})
                </div>
                {serverImageDebug?.promptRefinerError && (
                  <div className="mt-1 font-mono text-[10px] text-clay-deep">
                    refiner error: {serverImageDebug.promptRefinerError}
                  </div>
                )}
                {serverImageDebug?.footprintVisionError && (
                  <div className="mt-1 font-mono text-[10px] text-clay-deep">
                    vision error: {serverImageDebug.footprintVisionError}
                  </div>
                )}
              </div>
              <div className="lg:col-span-2">
                <div className="mb-1 font-grotesk text-[10px] font-semibold uppercase tracking-[0.18em] text-faint">
                  Footprint analysis JSON
                </div>
                <pre className="max-h-56 overflow-auto whitespace-pre-wrap border border-line bg-paper p-3 font-mono text-[10px] leading-relaxed text-ink-soft">
                  {serverImageDebug?.footprintAnalysisJson ?? "—"}
                </pre>
              </div>
              <div className="lg:col-span-2 font-mono text-[10px] text-faint">
                conceptPublicId: <span className="text-ink-soft">{conceptRef ?? "—"}</span>
              </div>
            </div>
          </details>
        </div>
      </section>

      {/* ── FOOTER ───────────────────────────────────────────── */}
      <footer className="border-t border-line">
        <div className="mx-auto flex max-w-[1480px] items-center justify-between px-6 py-8 md:px-10">
          <span className="font-grotesk text-[11px] uppercase tracking-[0.22em] text-faint">
            ConstructAI · Koncept
          </span>
          <Link
            to="/"
            className="font-grotesk text-[11px] uppercase tracking-[0.22em] text-faint transition-colors hover:text-clay-deep"
          >
            Tillbaka till start
          </Link>
        </div>
      </footer>
    </div>
  );
}
