import { useMemo, useState, lazy, Suspense, Component } from "react";
import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import {
  ArrowLeftIcon,
  ArrowPathIcon,
  BoltIcon,
  CubeIcon,
  PhotoIcon,
  SparklesIcon,
  ArrowTopRightOnSquareIcon,
  ChevronLeftIcon,
  ChevronRightIcon,
} from "@heroicons/react/24/outline";
import { CheckCircleIcon } from "@heroicons/react/24/solid";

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
        <div className="rounded-xl border border-red-500/20 bg-red-500/[0.05] px-4 py-3 text-sm text-red-300">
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

  return (
    <div className="min-h-screen bg-[#07090F] text-slate-100 overflow-x-hidden">

      {/* ── BACKGROUND ─────────────────────────────────────────── */}
      <div aria-hidden="true" className="pointer-events-none fixed inset-0">
        <div className="absolute inset-0 bg-[radial-gradient(ellipse_80%_60%_at_50%_-10%,rgba(56,189,248,0.07),transparent)]" />
        <div className="absolute inset-0 bg-[radial-gradient(ellipse_50%_50%_at_85%_40%,rgba(16,185,129,0.05),transparent)]" />
        <div className="absolute inset-0 bg-[radial-gradient(ellipse_50%_50%_at_15%_85%,rgba(139,92,246,0.04),transparent)]" />
        <div className="absolute inset-0 bg-[linear-gradient(rgba(255,255,255,.012)_1px,transparent_1px),linear-gradient(90deg,rgba(255,255,255,.012)_1px,transparent_1px)] bg-[size:72px_72px]" />
      </div>

      {/* ── HEADER ──────────────────────────────────────────────── */}
      <header className="sticky top-0 z-50 border-b border-white/[0.05] bg-[#07090F]/85 backdrop-blur-2xl">
        <div className="mx-auto flex max-w-7xl items-center justify-between px-6 py-3.5">

          {/* Logo + breadcrumb */}
          <div className="flex items-center gap-2.5">
            <Link to="/" className="group flex items-center gap-2.5">
              <div className="relative flex h-8 w-8 items-center justify-center rounded-lg bg-gradient-to-br from-sky-500 to-blue-600 shadow-[0_0_16px_rgba(56,189,248,0.35)] transition-shadow duration-200 group-hover:shadow-[0_0_22px_rgba(56,189,248,0.5)]">
                <CubeIcon className="h-4 w-4 text-white" />
              </div>
              <span className="text-[15px] font-bold tracking-tight text-white">ConstructAI</span>
            </Link>
            <span className="text-white/20 select-none">/</span>
            <span className="text-sm text-slate-500">Generera koncept</span>
          </div>

          {/* Back */}
          <Link
            to="/"
            className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-white/[0.03] px-3.5 py-1.5 text-sm font-medium text-slate-400 transition-all duration-150 hover:bg-white/[0.07] hover:text-slate-200"
          >
            <ArrowLeftIcon className="h-3.5 w-3.5" />
            Startsidan
          </Link>
        </div>
      </header>

      {/* ── MAIN ────────────────────────────────────────────────── */}
      <main className="relative mx-auto max-w-7xl px-6 py-10">

        {/* Page intro */}
        <div className="mb-10">
          <div className="mb-3 inline-flex items-center gap-2 rounded-full border border-sky-500/25 bg-sky-500/10 px-4 py-1.5">
            <SparklesIcon className="h-3.5 w-3.5 text-sky-400" />
            <span className="text-xs font-semibold tracking-widest text-sky-300 uppercase">AI-driven design</span>
          </div>
          <h1 className="text-3xl font-extrabold tracking-[-0.02em] text-white md:text-[40px]">
            Generera ditt huskoncept
          </h1>
          <p className="mt-2 max-w-lg text-slate-400 leading-relaxed">
            Välj husform och stil, beskriv ditt hus — AI genererar en konceptbild och interaktiv planlösning.
          </p>
        </div>

        <div className="grid gap-6 lg:grid-cols-[440px_1fr] xl:grid-cols-[480px_1fr]">

          {/* ─── LEFT COLUMN: CONTROLS ─── */}
          <div className="space-y-4 lg:sticky lg:top-[72px] lg:self-start">

            {/* Step 1: House shape */}
            <div className="rounded-2xl border border-white/[0.07] bg-white/[0.025] p-6">
              <div className="mb-5 flex items-center gap-3">
                <div className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-sky-500/15 text-[11px] font-extrabold text-sky-400">
                  1
                </div>
                <div>
                  <div className="text-sm font-bold text-white">Välj husform</div>
                  <div className="text-xs text-slate-500">Bestämmer husets grundplatta och silhuett</div>
                </div>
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
                      className={[
                        "group relative overflow-hidden rounded-xl border text-left transition-all duration-200",
                        active
                          ? "border-sky-500/40 bg-sky-500/[0.07] shadow-[0_0_24px_rgba(14,165,233,0.12)]"
                          : "border-white/[0.07] bg-white/[0.02] hover:border-white/[0.13] hover:bg-white/[0.04]",
                      ].join(" ")}
                      aria-pressed={active}
                    >
                      {active && (
                        <div className="absolute right-2 top-2 z-10">
                          <CheckCircleIcon className="h-4 w-4 text-sky-400" />
                        </div>
                      )}
                      <div className="h-[72px] w-full overflow-hidden bg-slate-950/50">
                        <img
                          src={shape.imageSrc}
                          alt={`Husform: ${shape.label}`}
                          className="h-full w-full object-contain p-2 transition-transform duration-200 group-hover:scale-105"
                          loading="lazy"
                        />
                      </div>
                      <div className="px-3 pb-3 pt-2">
                        <div className={`text-sm font-semibold ${active ? "text-sky-200" : "text-slate-200"}`}>
                          {shape.label}
                        </div>
                        <div className="mt-0.5 text-[11px] text-slate-500">{shape.shortHint}</div>
                      </div>
                    </button>
                  );
                })}
              </div>

              {!selectedHouseShape && (
                <div className="mt-3 flex items-center gap-2 rounded-lg border border-amber-500/20 bg-amber-500/[0.04] px-3 py-2">
                  <span className="text-xs text-amber-400/80">Välj en husform för att fortsätta</span>
                </div>
              )}
            </div>

            {/* Step 2: Style preset */}
            <div className="rounded-2xl border border-white/[0.07] bg-white/[0.025] p-6">
              <div className="mb-5 flex items-center gap-3">
                <div className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-sky-500/15 text-[11px] font-extrabold text-sky-400">
                  2
                </div>
                <div>
                  <div className="text-sm font-bold text-white">Arkitekturstil</div>
                  <div className="text-xs text-slate-500">Styr husets karaktär och materialval</div>
                </div>
              </div>

              <div className="grid grid-cols-2 gap-2">
                {(Object.keys(PRESETS) as PresetKey[]).map((key) => {
                  const active = preset === key;
                  return (
                    <button
                      key={key}
                      type="button"
                      onClick={() => setPreset(key)}
                      className={[
                        "rounded-xl border px-4 py-3 text-left transition-all duration-150",
                        active
                          ? "border-sky-500/40 bg-sky-500/10 shadow-[0_0_14px_rgba(14,165,233,0.1)]"
                          : "border-white/[0.07] bg-white/[0.02] hover:border-white/[0.12] hover:bg-white/[0.04]",
                      ].join(" ")}
                    >
                      <div className={`text-sm font-semibold ${active ? "text-sky-200" : "text-slate-200"}`}>
                        {PRESETS[key].label}
                      </div>
                      <div className="mt-0.5 text-[11px] text-slate-500">{PRESETS[key].description}</div>
                    </button>
                  );
                })}
              </div>
            </div>

            {/* Step 3: Description */}
            <div className="rounded-2xl border border-white/[0.07] bg-white/[0.025] p-6">
              <div className="mb-5 flex items-center gap-3">
                <div className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-sky-500/15 text-[11px] font-extrabold text-sky-400">
                  3
                </div>
                <div>
                  <div className="text-sm font-bold text-white">Beskriv huset</div>
                  <div className="text-xs text-slate-500">Ange mått, våningar, tak och önskemål</div>
                </div>
              </div>

              <textarea
                value={prompt}
                onChange={(e) => setPrompt(e.target.value)}
                rows={5}
                placeholder="Ex: 2 våningar, 12×8m, sadeltak, stor balkong på framsidan, stora fönster mot söder..."
                className="w-full resize-none rounded-xl border border-white/[0.08] bg-slate-950/60 p-4 text-sm text-slate-100 placeholder:text-slate-600 outline-none transition-colors duration-150 focus:border-sky-500/40 focus:bg-slate-950/80"
              />
              <div className="mt-2 flex items-center justify-between">
                <div className="text-[11px] text-slate-600">Mått · våningar · taktyp · önskemål</div>
                <div className={`text-[11px] tabular-nums ${prompt.trim().length < 10 ? "text-slate-600" : "text-slate-400"}`}>
                  {prompt.length} tecken
                </div>
              </div>
            </div>

            {/* Image format */}
            <div className="rounded-2xl border border-white/[0.07] bg-white/[0.025] p-5">
              <div className="mb-3 text-sm font-bold text-white">Bildformat</div>
              <div className="grid grid-cols-3 gap-2">
                {IMAGE_SIZES.map((opt) => {
                  const active = size === opt.value;
                  return (
                    <button
                      key={opt.value}
                      type="button"
                      onClick={() => setSize(opt.value)}
                      className={[
                        "rounded-xl border px-3 py-2.5 text-center transition-all duration-150",
                        active
                          ? "border-sky-500/40 bg-sky-500/10 text-sky-200"
                          : "border-white/[0.07] bg-white/[0.02] text-slate-400 hover:border-white/[0.12] hover:bg-white/[0.04]",
                      ].join(" ")}
                    >
                      <div className="text-xs font-semibold">{opt.label}</div>
                      <div className="mt-0.5 font-mono text-[10px] text-slate-500">{opt.ratio}</div>
                    </button>
                  );
                })}
              </div>
            </div>

            {/* Generate CTA */}
            <button
              type="button"
              onClick={generate}
              disabled={!canGenerate}
              className="group w-full overflow-hidden rounded-xl bg-sky-500 px-6 py-3.5 text-sm font-bold text-white shadow-[0_0_28px_rgba(14,165,233,0.35)] transition-all duration-200 hover:bg-sky-400 hover:shadow-[0_0_40px_rgba(14,165,233,0.5)] disabled:cursor-not-allowed disabled:opacity-35 disabled:shadow-none"
            >
              <span className="flex items-center justify-center gap-2">
                {loading ? (
                  <>
                    <ArrowPathIcon className="h-4 w-4 animate-spin" />
                    Genererar konceptbild…
                  </>
                ) : (
                  <>
                    <SparklesIcon className="h-4 w-4 transition-transform duration-200 group-hover:scale-110" />
                    Generera konceptbild
                  </>
                )}
              </span>
            </button>

            {/* Error */}
            {error && (
              <div className="rounded-xl border border-red-500/20 bg-red-500/[0.05] px-4 py-3 text-sm text-red-300">
                {error}
              </div>
            )}

            {/* Debug (collapsed by default) */}
            <details className="group rounded-xl border border-white/[0.04] bg-white/[0.015] p-4">
              <summary className="cursor-pointer text-[11px] text-slate-700 transition-colors hover:text-slate-500 select-none">
                Debug / Prompt preview
              </summary>
              <div className="mt-3 space-y-3">
                <div>
                  <div className="mb-1 text-[10px] font-semibold uppercase tracking-wide text-slate-600">UI preview</div>
                  <pre className="whitespace-pre-wrap text-[10px] leading-relaxed text-slate-600">{debugPrompt}</pre>
                </div>
                <div>
                  <div className="mb-1 text-[10px] font-semibold uppercase tracking-wide text-slate-600">Server basePrompt</div>
                  <pre className="whitespace-pre-wrap text-[10px] leading-relaxed text-slate-600">{serverPrompt ?? "—"}</pre>
                </div>
                <div>
                  <div className="mb-1 text-[10px] font-semibold uppercase tracking-wide text-slate-600">Refined prompt (pre gpt-image-1)</div>
                  <pre className="whitespace-pre-wrap text-[10px] leading-relaxed text-slate-600">{serverRefinedPrompt ?? "—"}</pre>
                </div>
                <div>
                  <div className="mb-1 text-[10px] font-semibold uppercase tracking-wide text-slate-600">Prompt sent to gpt-image-1</div>
                  <pre className="whitespace-pre-wrap text-[10px] leading-relaxed text-slate-600">{serverImagePromptUsed ?? "—"}</pre>
                </div>
                <div className="rounded-lg border border-white/[0.04] bg-black/10 p-2">
                  <div className="mb-1 text-[10px] font-semibold uppercase tracking-wide text-slate-600">Image debug</div>
                  <div className="text-[10px] leading-relaxed text-slate-600">
                    refiner: {serverImageDebug?.promptRefinerEnabled ? "on" : "off"} / {serverImageDebug?.promptRefinerApplied ? "applied" : "fallback"} ({serverImageDebug?.promptRefinerModel ?? "—"})
                  </div>
                  <div className="text-[10px] leading-relaxed text-slate-600">
                    vision: {serverImageDebug?.footprintVisionEnabled ? "on" : "off"} / {serverImageDebug?.footprintVisionApplied ? "applied" : "fallback"} ({serverImageDebug?.footprintVisionModel ?? "—"})
                  </div>
                  {serverImageDebug?.promptRefinerError && (
                    <div className="mt-1 text-[10px] text-amber-400/80">
                      refiner error: {serverImageDebug.promptRefinerError}
                    </div>
                  )}
                  {serverImageDebug?.footprintVisionError && (
                    <div className="mt-1 text-[10px] text-amber-400/80">
                      vision error: {serverImageDebug.footprintVisionError}
                    </div>
                  )}
                </div>
                <div>
                  <div className="mb-1 text-[10px] font-semibold uppercase tracking-wide text-slate-600">Footprint analysis JSON</div>
                  <pre className="max-h-48 overflow-auto whitespace-pre-wrap text-[10px] leading-relaxed text-slate-600">
                    {serverImageDebug?.footprintAnalysisJson ?? "—"}
                  </pre>
                </div>
                <div className="text-[10px] text-slate-700">
                  conceptPublicId: <span className="text-slate-500">{conceptRef ?? "—"}</span>
                </div>
              </div>
            </details>
          </div>

          {/* ─── RIGHT COLUMN: OUTPUT ─── */}
          <div className="space-y-6">

            {/* ── Concept image card ── */}
            <div className="overflow-hidden rounded-2xl border border-white/[0.07] bg-white/[0.025]">

              {/* Card header */}
              <div className="flex items-center justify-between border-b border-white/[0.05] px-6 py-4">
                <div>
                  <div className="text-sm font-bold text-white">Konceptbild</div>
                  <div className="mt-0.5 text-xs text-slate-500">AI-genererad exteriörvisualisering</div>
                </div>
                {imageUrl && (
                  <a
                    href={imageUrl}
                    target="_blank"
                    rel="noreferrer"
                    className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-slate-400 transition-all duration-150 hover:bg-white/[0.07] hover:text-slate-200"
                  >
                    <ArrowTopRightOnSquareIcon className="h-3.5 w-3.5" />
                    Öppna original
                  </a>
                )}
              </div>

              {/* Image area */}
              {loading ? (
                <div className="relative flex min-h-[320px] items-center justify-center bg-slate-950/60">
                  <div className="absolute inset-0 animate-pulse bg-gradient-to-br from-sky-950/30 via-[#07090F]/60 to-blue-950/30" />
                  <div className="relative flex flex-col items-center gap-4 text-center px-8">
                    <div className="relative">
                      <div className="h-14 w-14 rounded-2xl border border-sky-500/20 bg-sky-500/[0.06] flex items-center justify-center">
                        <ArrowPathIcon className="h-6 w-6 animate-spin text-sky-500/70" />
                      </div>
                      <div className="absolute -inset-2 rounded-3xl bg-sky-500/5 blur-xl animate-pulse" />
                    </div>
                    <div>
                      <div className="text-sm font-semibold text-slate-300">AI genererar din konceptbild</div>
                      <div className="mt-1 text-xs text-slate-500">Vanligtvis 15–30 sekunder</div>
                    </div>
                    <div className="flex gap-1.5">
                      <div className="h-1.5 w-1.5 rounded-full bg-sky-500/40 animate-pulse [animation-delay:0ms]" />
                      <div className="h-1.5 w-1.5 rounded-full bg-sky-500/40 animate-pulse [animation-delay:200ms]" />
                      <div className="h-1.5 w-1.5 rounded-full bg-sky-500/40 animate-pulse [animation-delay:400ms]" />
                    </div>
                  </div>
                </div>
              ) : imageUrl ? (
                <div className="relative">
                  <img
                    src={imageUrl}
                    alt="Huskoncept"
                    className="w-full object-cover max-h-[540px]"
                  />
                  {/* Overlay metadata bar */}
                  <div className="absolute bottom-0 left-0 right-0 bg-gradient-to-t from-[#07090F]/90 via-[#07090F]/40 to-transparent px-5 py-4">
                    <div className="flex flex-wrap items-center gap-2">
                      <div className="flex items-center gap-1.5">
                        <div className="h-1.5 w-1.5 rounded-full bg-emerald-400 shadow-[0_0_6px_rgba(52,211,153,0.8)]" />
                        <span className="text-xs font-medium text-slate-300">Genererad</span>
                      </div>
                      <span className="text-white/15">·</span>
                      <span className="rounded-full border border-white/[0.08] bg-white/[0.05] px-2 py-0.5 text-[11px] text-slate-400">
                        {PRESETS[preset].label}
                      </span>
                      {selectedHouseShape && (
                        <span className="rounded-full border border-white/[0.08] bg-white/[0.05] px-2 py-0.5 text-[11px] text-slate-400">
                          {HOUSE_SHAPES[selectedHouseShape].label}
                        </span>
                      )}
                      <span className="rounded-full border border-white/[0.08] bg-white/[0.05] px-2 py-0.5 font-mono text-[11px] text-slate-400">
                        {activeSize.ratio}
                      </span>
                    </div>
                  </div>
                </div>
              ) : (
                /* Empty state */
                <div className="flex flex-col items-center justify-center gap-5 py-24 text-center">
                  <div className="relative flex h-20 w-20 items-center justify-center rounded-2xl border border-white/[0.07] bg-white/[0.02]">
                    <PhotoIcon className="h-10 w-10 text-slate-700" />
                    <div className="absolute -inset-3 rounded-3xl bg-white/[0.01] blur-xl" />
                  </div>
                  <div>
                    <div className="text-sm font-semibold text-slate-500">Ingen bild genererad ännu</div>
                    <div className="mt-1.5 text-xs text-slate-700 max-w-xs">
                      Konfigurera ditt hus i panelen till vänster och klicka på knappen för att generera.
                    </div>
                  </div>
                  {/* Visual steps hint */}
                  <div className="flex items-center gap-2 text-xs text-slate-700">
                    <span className="flex h-5 w-5 items-center justify-center rounded-full bg-white/[0.03] border border-white/[0.05] text-[10px] font-bold">1</span>
                    <span>Husform</span>
                    <span className="text-white/10">→</span>
                    <span className="flex h-5 w-5 items-center justify-center rounded-full bg-white/[0.03] border border-white/[0.05] text-[10px] font-bold">2</span>
                    <span>Stil</span>
                    <span className="text-white/10">→</span>
                    <span className="flex h-5 w-5 items-center justify-center rounded-full bg-white/[0.03] border border-white/[0.05] text-[10px] font-bold">3</span>
                    <span>Beskrivning</span>
                  </div>
                </div>
              )}
            </div>

            {/* ── Floor plan card — unlocked after concept generated ── */}
            {conceptRef ? (
              <div className="overflow-hidden rounded-2xl border border-white/[0.07] bg-white/[0.025]">

                {/* Card header */}
                <div className="flex flex-wrap items-center justify-between gap-3 border-b border-white/[0.05] px-6 py-4">
                  <div>
                    <div className="flex items-center gap-2.5">
                      <div className="text-sm font-bold text-white">Planlösning</div>
                      <span className="rounded-full border border-emerald-500/25 bg-emerald-500/10 px-2.5 py-0.5 text-[10px] font-bold uppercase tracking-widest text-emerald-400">
                        Nästa steg
                      </span>
                    </div>
                    <div className="mt-0.5 text-xs text-slate-500">
                      Interaktiv planlösning baserad på konceptet
                    </div>
                  </div>

                  {floorPlanSvg && floorPlanSvg.length > 0 && (
                    <div className="flex items-center gap-2">
                      <button
                        type="button"
                        onClick={() => setSvgRotation((r) => (r - 90 + 360) % 360)}
                        className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-slate-400 transition-all duration-150 hover:bg-white/[0.07] hover:text-slate-200"
                        title="Rotera vänster"
                      >
                        <ChevronLeftIcon className="h-3.5 w-3.5" />
                        Rotera
                      </button>
                      <button
                        type="button"
                        onClick={() => setSvgRotation((r) => (r + 90) % 360)}
                        className="inline-flex items-center gap-1.5 rounded-lg border border-white/[0.08] bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-slate-400 transition-all duration-150 hover:bg-white/[0.07] hover:text-slate-200"
                        title="Rotera höger"
                      >
                        Rotera
                        <ChevronRightIcon className="h-3.5 w-3.5" />
                      </button>
                    </div>
                  )}
                </div>

                <div className="space-y-5 p-6">
                  <FloorPlanPrompt
                    disabled={!conceptRef}
                    loading={planLoading}
                    error={planError}
                    onGenerate={(args) => generateFloorPlan(args)}
                  />

                  <FloorPlanViewer
                    svgFloors={floorPlanSvg}
                    roomData={floorPlanRoomData}
                    layoutMeta={floorPlanLayoutMeta}
                    rotation={svgRotation}
                    heightPx={420}
                  />
                </div>
              </div>
            ) : (
              /* Locked state hint */
              <div className="rounded-2xl border border-dashed border-white/[0.06] p-6">
                <div className="flex items-start gap-4">
                  <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl border border-white/[0.06] bg-white/[0.02]">
                    <BoltIcon className="h-4 w-4 text-slate-600" />
                  </div>
                  <div>
                    <div className="text-sm font-semibold text-slate-600">Planlösning låses upp</div>
                    <div className="mt-1 text-xs leading-relaxed text-slate-700">
                      Generera en konceptbild för att sedan skapa en interaktiv planlösning med rumsdata, ytor och detaljer.
                    </div>
                  </div>
                </div>
              </div>
            )}

            {/* ── 3D-modell card — unlocked after floor plan generated ── */}
            {floorPlanSvg && floorPlanSvg.length > 0 ? (
              <div className="overflow-hidden rounded-2xl border border-white/[0.07] bg-white/[0.025]">

                {/* Card header */}
                <div className="flex flex-wrap items-center justify-between gap-3 border-b border-white/[0.05] px-6 py-4">
                  <div>
                    <div className="flex items-center gap-2.5">
                      <div className="text-sm font-bold text-white">3D-modell</div>
                      <span className="rounded-full border border-violet-500/25 bg-violet-500/10 px-2.5 py-0.5 text-[10px] font-bold uppercase tracking-widest text-violet-400">
                        Steg 3
                      </span>
                    </div>
                    <div className="mt-0.5 text-xs text-slate-500">
                      Interaktiv 3D-modell baserad på konceptbilden
                    </div>
                  </div>
                </div>

                <div className="space-y-4 p-6">
                  {/* Generate button */}
                  {!model3dData && (
                    <button
                      type="button"
                      onClick={generate3DModel}
                      disabled={model3dLoading}
                      className="group w-full overflow-hidden rounded-xl border border-violet-500/30 bg-violet-500/10 px-6 py-3.5 text-sm font-bold text-violet-300 shadow-[0_0_20px_rgba(139,92,246,0.15)] transition-all duration-200 hover:bg-violet-500/20 hover:border-violet-500/50 hover:shadow-[0_0_30px_rgba(139,92,246,0.25)] disabled:cursor-not-allowed disabled:opacity-40"
                    >
                      <span className="flex items-center justify-center gap-2">
                        {model3dLoading ? (
                          <>
                            <ArrowPathIcon className="h-4 w-4 animate-spin" />
                            Genererar 3D-modell…
                          </>
                        ) : (
                          <>
                            <CubeIcon className="h-4 w-4 transition-transform duration-200 group-hover:scale-110" />
                            Generera 3D-modell
                          </>
                        )}
                      </span>
                    </button>
                  )}

                  {/* Loading state */}
                  {model3dLoading && (
                    <div className="relative flex min-h-[200px] items-center justify-center rounded-xl bg-slate-950/60">
                      <div className="absolute inset-0 animate-pulse rounded-xl bg-gradient-to-br from-violet-950/30 via-[#07090F]/60 to-purple-950/30" />
                      <div className="relative flex flex-col items-center gap-3 text-center px-8">
                        <div className="h-12 w-12 rounded-xl border border-violet-500/20 bg-violet-500/[0.06] flex items-center justify-center">
                          <ArrowPathIcon className="h-5 w-5 animate-spin text-violet-500/70" />
                        </div>
                        <div className="text-sm font-semibold text-slate-300">AI analyserar husgeometrin</div>
                        <div className="text-xs text-slate-500">Vanligtvis 10–20 sekunder</div>
                      </div>
                    </div>
                  )}

                  {/* Error */}
                  {model3dError && (
                    <div className="rounded-xl border border-red-500/20 bg-red-500/[0.05] px-4 py-3 text-sm text-red-300">
                      {model3dError}
                    </div>
                  )}

                  {/* 3D viewer */}
                  {model3dData && !model3dLoading && (
                    <>
                      <Viewer3DErrorBoundary>
                        <Suspense fallback={
                          <div className="flex h-[460px] items-center justify-center rounded-xl bg-slate-950/60 text-xs text-slate-500">
                            Laddar 3D-viewer…
                          </div>
                        }>
                          <House3DViewer geometry={model3dData} heightPx={460} />
                        </Suspense>
                      </Viewer3DErrorBoundary>
                      <div className="flex items-center justify-between pt-1">
                        <div className="text-[11px] text-slate-600">
                          Dra för att rotera · Scrollhjul för zoom · Högerklick för panning
                        </div>
                        <button
                          type="button"
                          onClick={() => { setModel3dData(null); setModel3dError(null); }}
                          className="text-[11px] text-slate-600 hover:text-slate-400 transition-colors"
                        >
                          Återgenerera
                        </button>
                      </div>
                      {/* Meta info */}
                      <div className="flex flex-wrap gap-2 pt-1">
                        <span className="rounded-full border border-white/[0.07] bg-white/[0.02] px-2.5 py-1 text-[11px] text-slate-500 capitalize">
                          {model3dData.roof.type === "gabled" ? "Sadeltak" :
                           model3dData.roof.type === "flat" ? "Platt tak" :
                           model3dData.roof.type === "hip" ? "Valmtak" : "Pulpettak"}
                        </span>
                        <span className="rounded-full border border-white/[0.07] bg-white/[0.02] px-2.5 py-1 text-[11px] text-slate-500">
                          {model3dData.building.widthM.toFixed(1)} × {model3dData.building.depthM.toFixed(1)} m
                        </span>
                        <span className="rounded-full border border-white/[0.07] bg-white/[0.02] px-2.5 py-1 text-[11px] text-slate-500">
                          {model3dData.building.floors} vån · {model3dData.building.floorHeightM.toFixed(1)} m/vån
                        </span>
                        <span className="inline-flex items-center gap-1.5 rounded-full border border-white/[0.07] bg-white/[0.02] px-2.5 py-1 text-[11px] text-slate-500">
                          <span
                            className="h-2.5 w-2.5 rounded-full border border-white/10"
                            style={{ backgroundColor: model3dData.materials.facadeColor }}
                          />
                          Fasad
                        </span>
                        <span className="inline-flex items-center gap-1.5 rounded-full border border-white/[0.07] bg-white/[0.02] px-2.5 py-1 text-[11px] text-slate-500">
                          <span
                            className="h-2.5 w-2.5 rounded-full border border-white/10"
                            style={{ backgroundColor: model3dData.materials.roofColor }}
                          />
                          Tak
                        </span>
                      </div>
                    </>
                  )}
                </div>
              </div>
            ) : conceptRef ? (
              /* 3D locked – floor plan not yet generated */
              <div className="rounded-2xl border border-dashed border-white/[0.06] p-6">
                <div className="flex items-start gap-4">
                  <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl border border-white/[0.06] bg-white/[0.02]">
                    <CubeIcon className="h-4 w-4 text-slate-600" />
                  </div>
                  <div>
                    <div className="text-sm font-semibold text-slate-600">3D-modell låses upp</div>
                    <div className="mt-1 text-xs leading-relaxed text-slate-700">
                      Generera en planlösning för att sedan skapa en interaktiv 3D-modell av huset.
                    </div>
                  </div>
                </div>
              </div>
            ) : null}
          </div>
        </div>
      </main>
    </div>
  );
}
