import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import {
    BoltIcon,
    CubeIcon,
    DocumentCheckIcon,
    ArrowRightIcon,
    CheckCircleIcon,
    ArrowPathIcon,
    ShieldCheckIcon,
    Squares2X2Icon,
} from "@heroicons/react/24/outline";

type HealthResponse = {
    status: string;
    service?: string;
    time?: string;
};

export default function HomePage() {
    const [health, setHealth] = useState<HealthResponse | null>(null);
    const [healthError, setHealthError] = useState<string | null>(null);
    const [loadingHealth, setLoadingHealth] = useState<boolean>(true);

    useEffect(() => {
        let cancelled = false;

        async function load() {
            try {
                setLoadingHealth(true);
                setHealthError(null);
                const res = await fetch("http://localhost:5162/api/health");
                if (!res.ok) throw new Error(`HTTP ${res.status}`);
                const json = (await res.json()) as HealthResponse;
                if (!cancelled) setHealth(json);
            } catch (e) {
                if (!cancelled) setHealthError(e instanceof Error ? e.message : String(e));
            } finally {
                if (!cancelled) setLoadingHealth(false);
            }
        }

        load();
        return () => { cancelled = true; };
    }, []);

    const apiStatusDot = loadingHealth
        ? "bg-slate-400"
        : healthError
        ? "bg-red-400"
        : "bg-emerald-400 shadow-[0_0_6px_rgba(52,211,153,0.8)]";

    const apiStatusText = loadingHealth
        ? "Kontrollerar…"
        : healthError
        ? "Offline"
        : `Online${health?.service ? ` · ${health.service}` : ""}`;

    return (
        <div className="min-h-screen bg-[#07090F] text-slate-100 overflow-x-hidden">

            {/* ── BAKGRUND ─────────────────────────────────────────── */}
            <div aria-hidden="true" className="pointer-events-none fixed inset-0">
                {/* Mesh-gradient */}
                <div className="absolute inset-0 bg-[radial-gradient(ellipse_80%_60%_at_50%_-10%,rgba(56,189,248,0.09),transparent)]" />
                <div className="absolute inset-0 bg-[radial-gradient(ellipse_50%_50%_at_85%_40%,rgba(16,185,129,0.06),transparent)]" />
                <div className="absolute inset-0 bg-[radial-gradient(ellipse_50%_50%_at_15%_85%,rgba(139,92,246,0.06),transparent)]" />
                {/* Subtilt grid */}
                <div className="absolute inset-0 bg-[linear-gradient(rgba(255,255,255,.015)_1px,transparent_1px),linear-gradient(90deg,rgba(255,255,255,.015)_1px,transparent_1px)] bg-[size:72px_72px]" />
                {/* Gradient fade bottom */}
                <div className="absolute bottom-0 left-0 right-0 h-48 bg-gradient-to-t from-[#07090F] to-transparent" />
            </div>

            {/* ── HEADER ───────────────────────────────────────────── */}
            <header className="sticky top-0 z-50 border-b border-white/[0.05] bg-[#07090F]/85 backdrop-blur-2xl">
                <div className="mx-auto flex max-w-7xl items-center justify-between px-6 py-3.5">

                    {/* Logotyp */}
                    <div className="flex items-center gap-3">
                        <div className="relative flex h-8 w-8 items-center justify-center rounded-lg bg-gradient-to-br from-sky-500 to-blue-600 shadow-[0_0_16px_rgba(56,189,248,0.45)]">
                            <CubeIcon className="h-4 w-4 text-white" />
                        </div>
                        <span className="text-[15px] font-bold tracking-tight text-white">ConstructAI</span>
                    </div>

                    {/* Navigering (desktop) */}
                    <nav className="hidden items-center gap-7 md:flex">
                        {[
                            { href: "#features", label: "Funktioner" },
                            { href: "#flow", label: "Hur det fungerar" },
                            { href: "#example", label: "Exempel" },
                            { href: "#principles", label: "Principer" },
                        ].map((item) => (
                            <a
                                key={item.href}
                                href={item.href}
                                className="text-sm text-slate-400 transition-colors duration-150 hover:text-white"
                            >
                                {item.label}
                            </a>
                        ))}
                    </nav>

                    {/* Höger: API-status + CTA */}
                    <div className="flex items-center gap-3">
                        <div className="hidden items-center gap-2 rounded-full border border-white/[0.08] bg-white/[0.04] px-3 py-1.5 text-xs font-medium text-slate-400 md:flex">
                            <span className={`h-1.5 w-1.5 rounded-full ${apiStatusDot}`} />
                            API: {apiStatusText}
                        </div>
                        <Link
                            to="/concept"
                            className="inline-flex items-center gap-1.5 rounded-lg bg-sky-500 px-4 py-2 text-sm font-semibold text-white shadow-[0_0_20px_rgba(14,165,233,0.35)] transition-all duration-200 hover:bg-sky-400 hover:shadow-[0_0_28px_rgba(14,165,233,0.5)]"
                        >
                            Kom igång
                            <ArrowRightIcon className="h-3.5 w-3.5" />
                        </Link>
                    </div>
                </div>
            </header>

            <main className="relative">

                {/* ── HERO ─────────────────────────────────────────────── */}
                <section className="mx-auto max-w-7xl px-6 pt-24 pb-20 md:pt-36 md:pb-28">
                    <div className="grid items-center gap-14 lg:grid-cols-[1fr_480px]">

                        {/* Vänster: text */}
                        <div className="max-w-2xl">
                            {/* Badge */}
                            <div className="mb-6 inline-flex items-center gap-2 rounded-full border border-sky-500/25 bg-sky-500/10 px-4 py-1.5">
                                <BoltIcon className="h-3.5 w-3.5 text-sky-400" />
                                <span className="text-xs font-semibold tracking-wide text-sky-300 uppercase">
                                    AI-driven husdesign
                                </span>
                            </div>

                            {/* Rubrik */}
                            <h1 className="text-5xl font-extrabold tracking-[-0.02em] leading-[1.06] text-white md:text-[64px]">
                                Beskriv ditt hus.{" "}
                                <span className="bg-gradient-to-r from-sky-400 via-blue-400 to-emerald-400 bg-clip-text text-transparent">
                                    AI bygger det.
                                </span>
                            </h1>

                            {/* Underrubrik */}
                            <p className="mt-6 text-lg leading-relaxed text-slate-400 md:text-xl">
                                ConstructAI omvandlar din beskrivning till en validerad husspecifikation
                                och en interaktiv 3D-modell — deterministiskt, reproducerbart, direkt.
                            </p>

                            {/* Nyckelvärden */}
                            <div className="mt-9 flex flex-wrap gap-6 border-y border-white/[0.06] py-6">
                                {[
                                    { value: "3", label: "Steg från idé till 3D" },
                                    { value: "100%", label: "Deterministisk output" },
                                    { value: "JSON", label: "Öppet kontraktsformat" },
                                ].map((stat) => (
                                    <div key={stat.label}>
                                        <div className="text-2xl font-extrabold text-white">{stat.value}</div>
                                        <div className="mt-0.5 text-xs font-medium text-slate-500">{stat.label}</div>
                                    </div>
                                ))}
                            </div>

                            {/* CTA-knappar */}
                            <div className="mt-8 flex flex-wrap items-center gap-3">
                                <Link
                                    to="/concept"
                                    className="inline-flex items-center gap-2 rounded-xl bg-sky-500 px-6 py-3 text-sm font-bold text-white shadow-[0_0_28px_rgba(14,165,233,0.4)] transition-all duration-200 hover:bg-sky-400 hover:shadow-[0_0_36px_rgba(14,165,233,0.55)]"
                                >
                                    Generera huskoncept
                                    <ArrowRightIcon className="h-4 w-4" />
                                </Link>
                                <a
                                    href="#flow"
                                    className="inline-flex items-center gap-2 rounded-xl border border-white/10 bg-white/[0.04] px-6 py-3 text-sm font-semibold text-slate-200 transition-all duration-200 hover:bg-white/[0.08]"
                                >
                                    Hur det fungerar
                                </a>
                            </div>
                        </div>

                        {/* Höger: Pipeline-mockup */}
                        <div className="relative w-full">
                            {/* Glow bakom kortet */}
                            <div className="absolute -inset-4 rounded-3xl bg-gradient-to-br from-sky-500/15 via-blue-500/5 to-emerald-500/10 blur-2xl" />

                            <div className="relative rounded-2xl border border-white/[0.07] bg-white/[0.025] p-5 shadow-[0_32px_80px_rgba(0,0,0,0.55)]">
                                {/* MacOS-knappar */}
                                <div className="mb-5 flex items-center gap-2">
                                    <div className="h-2.5 w-2.5 rounded-full bg-red-500/50" />
                                    <div className="h-2.5 w-2.5 rounded-full bg-yellow-500/50" />
                                    <div className="h-2.5 w-2.5 rounded-full bg-emerald-500/50" />
                                    <div className="ml-auto rounded bg-white/[0.04] px-2 py-0.5 font-mono text-[10px] text-slate-500">
                                        pipeline.ts
                                    </div>
                                </div>

                                <div className="space-y-2.5">
                                    {/* Steg 1 */}
                                    <div className="rounded-xl border border-white/[0.05] bg-slate-950/70 p-4">
                                        <div className="mb-2 flex items-center gap-2">
                                            <span className="rounded bg-sky-500/20 px-1.5 py-0.5 font-mono text-[10px] font-semibold text-sky-400">
                                                01
                                            </span>
                                            <span className="text-[11px] font-semibold text-slate-500">Användarens input</span>
                                        </div>
                                        <pre className="font-mono text-[11px] leading-relaxed text-slate-300">{`Stil: modern  ·  Våningar: 2
Mått: 12m × 8m  ·  Tak: sadeltak`}</pre>
                                    </div>

                                    {/* Connector */}
                                    <div className="flex items-center justify-center py-0.5">
                                        <div className="flex items-center gap-2 rounded-full border border-white/[0.06] bg-white/[0.03] px-3.5 py-1.5">
                                            <BoltIcon className="h-3 w-3 text-sky-400" />
                                            <span className="text-[11px] font-semibold text-slate-400">
                                                AI tolkar & validerar
                                            </span>
                                        </div>
                                    </div>

                                    {/* Steg 2 */}
                                    <div className="rounded-xl border border-white/[0.05] bg-slate-950/70 p-4">
                                        <div className="mb-2 flex items-center gap-2">
                                            <span className="rounded bg-emerald-500/20 px-1.5 py-0.5 font-mono text-[10px] font-semibold text-emerald-400">
                                                02
                                            </span>
                                            <span className="text-[11px] font-semibold text-slate-500">HouseSpec (JSON)</span>
                                        </div>
                                        <pre className="font-mono text-[11px] leading-relaxed text-slate-300">{`{ "shape": { "w": 12, "d": 8 },
  "floors": 2, "roof": "gable",
  "features": { "balcony": true } }`}</pre>
                                    </div>

                                    {/* Connector */}
                                    <div className="flex items-center justify-center py-0.5">
                                        <div className="flex items-center gap-2 rounded-full border border-white/[0.06] bg-white/[0.03] px-3.5 py-1.5">
                                            <CubeIcon className="h-3 w-3 text-emerald-400" />
                                            <span className="text-[11px] font-semibold text-slate-400">
                                                3D-motor genererar geometri
                                            </span>
                                        </div>
                                    </div>

                                    {/* Steg 3 */}
                                    <div className="rounded-xl border border-emerald-500/15 bg-emerald-500/[0.04] p-4">
                                        <div className="mb-2 flex items-center gap-2">
                                            <span className="rounded bg-emerald-500/20 px-1.5 py-0.5 font-mono text-[10px] font-semibold text-emerald-400">
                                                03
                                            </span>
                                            <span className="text-[11px] font-semibold text-slate-500">Interaktiv 3D-modell</span>
                                        </div>
                                        <div className="grid h-16 place-items-center rounded-lg border border-emerald-500/10 bg-slate-950/50">
                                            <div className="flex items-center gap-3 text-[11px] text-slate-400">
                                                <CubeIcon className="h-5 w-5 text-emerald-400/70" />
                                                Rotera · Zooma · Utforska
                                            </div>
                                        </div>
                                    </div>
                                </div>

                                {/* Taggar */}
                                <div className="mt-4 flex flex-wrap gap-2">
                                    <span className="rounded-full border border-emerald-500/20 bg-emerald-500/10 px-2.5 py-1 text-[10px] font-semibold text-emerald-300">
                                        Reproducerbart
                                    </span>
                                    <span className="rounded-full border border-white/[0.06] bg-white/[0.03] px-2.5 py-1 text-[10px] font-semibold text-slate-400">
                                        Deterministiskt
                                    </span>
                                    <span className="rounded-full border border-white/[0.06] bg-white/[0.03] px-2.5 py-1 text-[10px] font-semibold text-slate-400">
                                        Validerbart
                                    </span>
                                </div>
                            </div>
                        </div>
                    </div>
                </section>

                {/* ── FUNKTIONER ────────────────────────────────────────── */}
                <section id="features" className="mx-auto max-w-7xl px-6 py-24">
                    <div className="mb-14 text-center">
                        <div className="mb-4 inline-flex items-center gap-2 rounded-full border border-white/[0.08] bg-white/[0.04] px-4 py-1.5">
                            <span className="text-xs font-semibold uppercase tracking-wide text-slate-400">
                                Nyckelkapaciteter
                            </span>
                        </div>
                        <h2 className="text-3xl font-extrabold tracking-tight text-white md:text-4xl">
                            Byggt för precision och förutsägbarhet
                        </h2>
                        <p className="mt-4 mx-auto max-w-xl text-slate-400">
                            Varje komponent i systemet är designad för att ge reproducerbara resultat
                            du kan lita på och förstå.
                        </p>
                    </div>

                    <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
                        {[
                            {
                                Icon: BoltIcon,
                                accent: "sky",
                                title: "AI-tolkning",
                                desc: "Naturliga språkbeskrivningar omvandlas till strukturerade husspecifikationer med hög precision.",
                            },
                            {
                                Icon: DocumentCheckIcon,
                                accent: "emerald",
                                title: "Automatisk validering",
                                desc: "HouseSpec kontrolleras mot schema och fysiska regler. Fel rapporteras omedelbart med tydliga förklaringar.",
                            },
                            {
                                Icon: CubeIcon,
                                accent: "violet",
                                title: "Deterministisk 3D",
                                desc: "Samma specifikation ger alltid samma modell. Inga slumpmässiga resultat — full kontroll och testbarhet.",
                            },
                            {
                                Icon: ArrowPathIcon,
                                accent: "amber",
                                title: "Snabb iteration",
                                desc: "Ändra din beskrivning och se uppdaterad 3D direkt. Pipeline-flödet är optimerat för snabba feedbackloopar.",
                            },
                            {
                                Icon: ShieldCheckIcon,
                                accent: "rose",
                                title: "Öppet kontraktsformat",
                                desc: "HouseSpec är ren JSON — versionerbar, läsbar och integrerbar med externa verktyg och system.",
                            },
                            {
                                Icon: Squares2X2Icon,
                                accent: "sky",
                                title: "Interaktiv utforskning",
                                desc: "Rotera, zooma och inspektera din 3D-modell direkt i webbläsaren utan extern programvara.",
                            },
                        ].map(({ Icon, accent, title, desc }) => {
                            const styles: Record<string, { card: string; icon: string; dot: string }> = {
                                sky: {
                                    card: "border-sky-500/15 hover:border-sky-500/30 hover:bg-sky-500/[0.04]",
                                    icon: "text-sky-400 bg-sky-500/10",
                                    dot: "bg-sky-400",
                                },
                                emerald: {
                                    card: "border-emerald-500/15 hover:border-emerald-500/30 hover:bg-emerald-500/[0.04]",
                                    icon: "text-emerald-400 bg-emerald-500/10",
                                    dot: "bg-emerald-400",
                                },
                                violet: {
                                    card: "border-violet-500/15 hover:border-violet-500/30 hover:bg-violet-500/[0.04]",
                                    icon: "text-violet-400 bg-violet-500/10",
                                    dot: "bg-violet-400",
                                },
                                amber: {
                                    card: "border-amber-500/15 hover:border-amber-500/30 hover:bg-amber-500/[0.04]",
                                    icon: "text-amber-400 bg-amber-500/10",
                                    dot: "bg-amber-400",
                                },
                                rose: {
                                    card: "border-rose-500/15 hover:border-rose-500/30 hover:bg-rose-500/[0.04]",
                                    icon: "text-rose-400 bg-rose-500/10",
                                    dot: "bg-rose-400",
                                },
                            };
                            const s = styles[accent] ?? styles.sky;
                            return (
                                <div
                                    key={title}
                                    className={`group rounded-2xl border bg-white/[0.02] p-6 transition-all duration-200 ${s.card}`}
                                >
                                    <div className={`mb-4 inline-flex h-10 w-10 items-center justify-center rounded-xl ${s.icon}`}>
                                        <Icon className="h-5 w-5" />
                                    </div>
                                    <h3 className="text-base font-bold text-white">{title}</h3>
                                    <p className="mt-2 text-sm leading-relaxed text-slate-400">{desc}</p>
                                </div>
                            );
                        })}
                    </div>
                </section>

                {/* ── HUR DET FUNGERAR ──────────────────────────────────── */}
                <section id="flow" className="mx-auto max-w-7xl px-6 py-24">
                    <div className="mb-14">
                        <div className="mb-4 inline-flex items-center gap-2 rounded-full border border-white/[0.08] bg-white/[0.04] px-4 py-1.5">
                            <span className="text-xs font-semibold uppercase tracking-wide text-slate-400">Flöde</span>
                        </div>
                        <h2 className="text-3xl font-extrabold tracking-tight text-white md:text-4xl">
                            Från ord till 3D — transparent varje steg
                        </h2>
                        <p className="mt-4 max-w-2xl text-slate-400">
                            Varje steg i pipeline är definierat och repeterbart.
                            Inget är "magiskt" — du förstår alltid exakt vad som händer och varför.
                        </p>
                    </div>

                    <div className="relative">
                        {/* Vertikal tidslinje (desktop) */}
                        <div
                            aria-hidden="true"
                            className="absolute left-[19px] top-6 bottom-6 w-px bg-gradient-to-b from-sky-500/60 via-emerald-500/40 to-violet-500/20 hidden md:block"
                        />

                        <div className="space-y-4">
                            {[
                                {
                                    n: "01",
                                    t: "Du beskriver huset",
                                    d: "Ange mått, våningar, taktyp och önskemål på naturlig svenska. Inputen struktureras för att minimera feltolkning.",
                                    color: "sky",
                                },
                                {
                                    n: "02",
                                    t: "AI skapar en husspecifikation",
                                    d: "Systemet tolkar din input och genererar en HouseSpec — ett JSON-kontrakt som exakt beskriver husets form och komponenter.",
                                    color: "sky",
                                },
                                {
                                    n: "03",
                                    t: "Specifikationen valideras",
                                    d: "HouseSpec kontrolleras mot schema och fysiska regler. Om något är ogiltigt visas ett exakt fel med vad som behöver korrigeras.",
                                    color: "emerald",
                                },
                                {
                                    n: "04",
                                    t: "3D byggs deterministiskt",
                                    d: "Frontend genererar 3D-modellen direkt från HouseSpec. Samma specifikation ger alltid samma visuella resultat — alltid.",
                                    color: "emerald",
                                },
                                {
                                    n: "05",
                                    t: "Du itererar och förfinar",
                                    d: "Ändra beskrivningen, få en ny spec, se uppdaterad 3D. Hela cykeln är optimerad för snabba iterationer.",
                                    color: "violet",
                                },
                                {
                                    n: "06",
                                    t: "Export och vidare användning",
                                    d: "HouseSpec kan användas som underlag för dokumentation, externa verktyg, export eller fortsatt systemintegration.",
                                    color: "violet",
                                },
                            ].map((step) => {
                                const dot: Record<string, string> = {
                                    sky: "bg-sky-400 shadow-[0_0_10px_rgba(56,189,248,0.7)]",
                                    emerald: "bg-emerald-400 shadow-[0_0_10px_rgba(52,211,153,0.7)]",
                                    violet: "bg-violet-400 shadow-[0_0_10px_rgba(167,139,250,0.7)]",
                                };
                                const num: Record<string, string> = {
                                    sky: "text-sky-400",
                                    emerald: "text-emerald-400",
                                    violet: "text-violet-400",
                                };
                                return (
                                    <div key={step.n} className="relative flex gap-5 md:gap-8">
                                        {/* Punkt på tidslinjen */}
                                        <div className="relative z-10 mt-5 flex h-10 w-10 shrink-0 items-center justify-center">
                                            <div className={`h-3 w-3 rounded-full border-2 border-[#07090F] ${dot[step.color]}`} />
                                        </div>

                                        {/* Kortinnehåll */}
                                        <div className="mb-3 flex-1 rounded-2xl border border-white/[0.06] bg-white/[0.02] p-5 transition-colors duration-200 hover:border-white/10 hover:bg-white/[0.035]">
                                            <div className={`text-[11px] font-extrabold uppercase tracking-widest ${num[step.color]}`}>
                                                {step.n}
                                            </div>
                                            <h3 className="mt-1 text-base font-bold text-white">{step.t}</h3>
                                            <p className="mt-1.5 text-sm leading-relaxed text-slate-400">{step.d}</p>
                                        </div>
                                    </div>
                                );
                            })}
                        </div>
                    </div>
                </section>

                {/* ── EXEMPEL ───────────────────────────────────────────── */}
                <section id="example" className="mx-auto max-w-7xl px-6 py-24">
                    <div className="overflow-hidden rounded-3xl border border-white/[0.06] bg-gradient-to-br from-white/[0.025] to-transparent">
                        <div className="p-8 md:p-12">
                            <div className="mb-4 inline-flex items-center gap-2 rounded-full border border-white/[0.08] bg-white/[0.04] px-4 py-1.5">
                                <span className="text-xs font-semibold uppercase tracking-wide text-slate-400">
                                    Konkret exempel
                                </span>
                            </div>
                            <h2 className="text-3xl font-extrabold tracking-tight text-white md:text-4xl">
                                Från mening till modell
                            </h2>
                            <p className="mt-3 max-w-2xl text-slate-400">
                                Se hur en naturlig beskrivning förvandlas till en validerad specifikation och en interaktiv 3D-modell.
                            </p>

                            <div className="mt-8 grid gap-4 md:grid-cols-3">
                                {/* Input */}
                                <div className="relative overflow-hidden rounded-2xl border border-sky-500/20 bg-sky-500/[0.04] p-6">
                                    <div className="absolute right-4 top-4 rounded-full bg-sky-500/15 px-2.5 py-0.5 text-[10px] font-bold uppercase tracking-wide text-sky-400">
                                        Input
                                    </div>
                                    <div className="mb-3 text-[11px] font-semibold uppercase tracking-wide text-slate-500">
                                        Användarens beskrivning
                                    </div>
                                    <blockquote className="text-sm italic leading-relaxed text-slate-200">
                                        "En modern villa i två plan, 12×8 meter, sadeltak och en balkong på framsidan."
                                    </blockquote>
                                    <div className="mt-5 flex items-center gap-2">
                                        <CheckCircleIcon className="h-4 w-4 shrink-0 text-sky-400" />
                                        <span className="text-xs text-slate-400">Naturligt språk accepterat</span>
                                    </div>
                                </div>

                                {/* Spec */}
                                <div className="relative overflow-hidden rounded-2xl border border-emerald-500/20 bg-emerald-500/[0.04] p-6">
                                    <div className="absolute right-4 top-4 rounded-full bg-emerald-500/15 px-2.5 py-0.5 text-[10px] font-bold uppercase tracking-wide text-emerald-400">
                                        Spec
                                    </div>
                                    <div className="mb-3 text-[11px] font-semibold uppercase tracking-wide text-slate-500">
                                        HouseSpec (validerad)
                                    </div>
                                    <pre className="font-mono text-xs leading-relaxed text-slate-200">{`width:   12
depth:   8
floors:  2
roof:    gable
balcony: true`}</pre>
                                    <div className="mt-5 flex items-center gap-2">
                                        <CheckCircleIcon className="h-4 w-4 shrink-0 text-emerald-400" />
                                        <span className="text-xs text-slate-400">Schema validerat ✓</span>
                                    </div>
                                </div>

                                {/* 3D */}
                                <div className="relative overflow-hidden rounded-2xl border border-violet-500/20 bg-violet-500/[0.04] p-6">
                                    <div className="absolute right-4 top-4 rounded-full bg-violet-500/15 px-2.5 py-0.5 text-[10px] font-bold uppercase tracking-wide text-violet-400">
                                        3D
                                    </div>
                                    <div className="mb-3 text-[11px] font-semibold uppercase tracking-wide text-slate-500">
                                        Interaktiv modell
                                    </div>
                                    <div className="grid h-28 place-items-center rounded-xl border border-violet-500/15 bg-slate-950/40">
                                        <div className="text-center">
                                            <CubeIcon className="mx-auto h-9 w-9 text-violet-400/60" />
                                            <div className="mt-2 text-xs text-slate-500">Rotera · Zooma · Inspektera</div>
                                        </div>
                                    </div>
                                    <div className="mt-5 flex items-center gap-2">
                                        <CheckCircleIcon className="h-4 w-4 shrink-0 text-violet-400" />
                                        <span className="text-xs text-slate-400">Deterministisk output</span>
                                    </div>
                                </div>
                            </div>
                        </div>
                    </div>
                </section>

                {/* ── PRINCIPER ─────────────────────────────────────────── */}
                <section id="principles" className="mx-auto max-w-7xl px-6 py-24">
                    <div className="mb-14 text-center">
                        <div className="mb-4 inline-flex items-center gap-2 rounded-full border border-white/[0.08] bg-white/[0.04] px-4 py-1.5">
                            <span className="text-xs font-semibold uppercase tracking-wide text-slate-400">
                                Designprinciper
                            </span>
                        </div>
                        <h2 className="text-3xl font-extrabold tracking-tight text-white md:text-4xl">
                            Byggt på rätt grunder
                        </h2>
                        <p className="mt-4 mx-auto max-w-xl text-slate-400">
                            Tre principer styr varje beslut i systemet.
                        </p>
                    </div>

                    <div className="grid gap-4 md:grid-cols-3">
                        {[
                            {
                                n: "01",
                                t: "Tydlighet före magi",
                                d: "Användaren ska alltid förstå vad som händer och varför. Inga svarta lådor, inga oväntade resultat.",
                            },
                            {
                                n: "02",
                                t: "Specen är sanningen",
                                d: "HouseSpec är det enda kontraktet mellan AI och 3D-motorn. Alla ändringar passerar alltid via specifikationen.",
                            },
                            {
                                n: "03",
                                t: "Reproducerbarhet",
                                d: "Samma input och spec ger alltid samma visuella resultat. Lätt att testa, debugga och kontinuerligt förbättra.",
                            },
                        ].map((p) => (
                            <div
                                key={p.t}
                                className="rounded-2xl border border-white/[0.06] bg-white/[0.02] p-8 text-center transition-colors duration-200 hover:border-white/10 hover:bg-white/[0.035]"
                            >
                                <div className="mx-auto mb-5 flex h-12 w-12 items-center justify-center rounded-2xl border border-white/[0.08] bg-white/[0.04] text-lg font-extrabold text-slate-300">
                                    {p.n}
                                </div>
                                <h3 className="text-base font-bold text-white">{p.t}</h3>
                                <p className="mt-2 text-sm leading-relaxed text-slate-400">{p.d}</p>
                            </div>
                        ))}
                    </div>
                </section>

                {/* ── CTA ───────────────────────────────────────────────── */}
                <section className="mx-auto max-w-7xl px-6 pb-28">
                    <div className="relative overflow-hidden rounded-3xl border border-sky-500/20 bg-gradient-to-br from-sky-900/30 via-blue-900/20 to-emerald-900/20 p-12 text-center md:p-16">
                        {/* Radial glow */}
                        <div
                            aria-hidden="true"
                            className="absolute inset-0 bg-[radial-gradient(ellipse_70%_70%_at_50%_50%,rgba(14,165,233,0.08),transparent)]"
                        />

                        <div className="relative">
                            <h2 className="text-3xl font-extrabold tracking-tight text-white md:text-4xl lg:text-5xl">
                                Redo att designa ditt första hus?
                            </h2>
                            <p className="mt-4 mx-auto max-w-xl text-slate-400">
                                Prova ConstructAI direkt — beskriv ditt hus på vanlig svenska
                                och se det ta form i realtid.
                            </p>
                            <div className="mt-8 flex flex-wrap justify-center gap-3">
                                <Link
                                    to="/concept"
                                    className="inline-flex items-center gap-2 rounded-xl bg-sky-500 px-8 py-3.5 text-sm font-bold text-white shadow-[0_0_28px_rgba(14,165,233,0.45)] transition-all duration-200 hover:bg-sky-400 hover:shadow-[0_0_40px_rgba(14,165,233,0.6)]"
                                >
                                    Generera huskoncept nu
                                    <ArrowRightIcon className="h-4 w-4" />
                                </Link>
                                <a
                                    href="#flow"
                                    className="inline-flex items-center gap-2 rounded-xl border border-white/10 bg-white/[0.05] px-8 py-3.5 text-sm font-semibold text-slate-200 transition-all duration-200 hover:bg-white/[0.09]"
                                >
                                    Läs om flödet
                                </a>
                            </div>
                        </div>
                    </div>
                </section>
            </main>

            {/* ── FOOTER ────────────────────────────────────────────── */}
            <footer className="border-t border-white/[0.05] bg-[#07090F]">
                <div className="mx-auto max-w-7xl px-6 py-10">
                    <div className="flex flex-col gap-6 md:flex-row md:items-center md:justify-between">
                        {/* Logotyp + tagline */}
                        <div className="flex items-center gap-3">
                            <div className="flex h-7 w-7 items-center justify-center rounded-lg bg-gradient-to-br from-sky-500 to-blue-600">
                                <CubeIcon className="h-3.5 w-3.5 text-white" />
                            </div>
                            <div>
                                <div className="text-sm font-bold text-white">ConstructAI</div>
                                <div className="text-xs text-slate-600">Systemutvecklingsprojekt VT26</div>
                            </div>
                        </div>

                        {/* Navlänkar */}
                        <nav className="flex flex-wrap gap-6">
                            {[
                                { href: "#features", label: "Funktioner" },
                                { href: "#flow", label: "Hur det fungerar" },
                                { href: "#example", label: "Exempel" },
                                { href: "#principles", label: "Principer" },
                            ].map((item) => (
                                <a
                                    key={item.href}
                                    href={item.href}
                                    className="text-sm text-slate-600 transition-colors duration-150 hover:text-slate-300"
                                >
                                    {item.label}
                                </a>
                            ))}
                        </nav>

                        {/* Copyright */}
                        <div className="text-xs text-slate-700">
                            © 2026 ConstructAI
                        </div>
                    </div>
                </div>
            </footer>
        </div>
    );
}
