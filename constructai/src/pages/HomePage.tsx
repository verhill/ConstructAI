import { lazy, Suspense, useRef } from "react";
import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import {
    motion,
    useMotionValue,
    useSpring,
    useMotionTemplate,
    useReducedMotion,
} from "framer-motion";

/* ────────────────────────────────────────────────────────────────────────
   ConstructAI — startsida
   Varm, redaktionell arkitektur. Bone-paper, varm ink, en återhållen
   lerfärgad accent. Fraunces (display, med kursiv som signatur) + Hanken
   Grotesk. Skarpa rektangulära former genomgående. Hjälten är en levande
   3D-modell renderad av projektets egen SceneBuilder.
   ──────────────────────────────────────────────────────────────────────── */

const HeroHouse = lazy(() => import("../components/home/HeroHouse"));

const EASE = [0.16, 1, 0.3, 1] as const;

const riseUp = {
    hidden: { opacity: 0, y: 18 },
    visible: { opacity: 1, y: 0, transition: { duration: 0.65, ease: EASE } },
};
const fadeOnly = {
    hidden: { opacity: 0 },
    visible: { opacity: 1, transition: { duration: 0.5, ease: EASE } },
};

const GRAIN =
    "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='140' height='140'%3E%3Cfilter id='n'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='0.9' numOctaves='3' stitchTiles='stitch'/%3E%3C/filter%3E%3Crect width='100%25' height='100%25' filter='url(%23n)'/%3E%3C/svg%3E";

/* ── Liten pil, tunn och redaktionell ──────────────────────────────────── */
function Arrow({ className = "" }: { className?: string }) {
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

/* ── Kicker-etikett ────────────────────────────────────────────────────── */
function Kicker({ children }: { children: ReactNode }) {
    return (
        <div className="font-grotesk text-[11px] font-semibold uppercase tracking-[0.22em] text-clay-deep">
            {children}
        </div>
    );
}

/* ── Avslöja vid scroll, respekterar prefers-reduced-motion ────────────── */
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

/* ── Magnetisk CTA: drar sig svagt mot pekaren (motion values, ej state) ─ */
function MagneticCTA({
    to,
    children,
    tone = "solid",
}: {
    to: string;
    children: ReactNode;
    tone?: "solid" | "invert";
}) {
    const reduce = useReducedMotion();
    const ref = useRef<HTMLDivElement>(null);
    const mx = useMotionValue(0);
    const my = useMotionValue(0);
    const sx = useSpring(mx, { stiffness: 150, damping: 15, mass: 0.1 });
    const sy = useSpring(my, { stiffness: 150, damping: 15, mass: 0.1 });
    const transform = useMotionTemplate`translate(${sx}px, ${sy}px)`;

    function onMove(e: React.MouseEvent) {
        if (reduce || !ref.current) return;
        const r = ref.current.getBoundingClientRect();
        mx.set((e.clientX - (r.left + r.width / 2)) * 0.28);
        my.set((e.clientY - (r.top + r.height / 2)) * 0.28);
    }
    function onLeave() {
        mx.set(0);
        my.set(0);
    }

    const base =
        "group inline-flex items-center gap-2.5 px-7 py-3.5 font-grotesk text-sm font-semibold transition-[transform,background-color,color] duration-200 ease-out-expo active:scale-[0.98] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-clay focus-visible:ring-offset-2";
    const skin =
        tone === "solid"
            ? "bg-ink text-canvas hover:bg-clay-deep focus-visible:ring-offset-canvas"
            : "bg-canvas text-ink hover:bg-clay hover:text-canvas focus-visible:ring-offset-ink";

    return (
        <motion.div
            ref={ref}
            onMouseMove={onMove}
            onMouseLeave={onLeave}
            style={reduce ? undefined : { transform }}
            className="inline-block"
        >
            <Link to={to} className={`${base} ${skin}`}>
                {children}
                <Arrow className="h-4 w-4 transition-transform duration-200 ease-out-expo group-hover:translate-x-0.5" />
            </Link>
        </motion.div>
    );
}

function HeroSkeleton() {
    return (
        <div className="flex h-full w-full items-center justify-center bg-ink">
            <span className="font-grotesk text-[11px] uppercase tracking-[0.2em] text-canvas/40">
                Renderar modell
            </span>
        </div>
    );
}

/* ── Data ───────────────────────────────────────────────────────────────── */
const STEPS = [
    {
        n: "01",
        tag: "Google Gemini Imagen",
        t: "Konceptbild",
        d: "Din beskrivning blir fotorealistiska konceptbilder som fångar form, material och ljus.",
    },
    {
        n: "02",
        tag: "Claude",
        t: "Planlösning",
        d: "Claude läser planritningen och tolkar rum, mått och hur ytorna hänger ihop.",
    },
    {
        n: "03",
        tag: "Claude",
        t: "HouseSpec",
        d: "Allt destilleras till HouseSpec, ett strukturerat JSON-kontrakt som beskriver huset exakt.",
    },
    {
        n: "04",
        tag: "Claude · Three.js",
        t: "3D-modell",
        d: "Claude genererar Three.js-koden och du får en interaktiv modell att utforska.",
    },
];

/* ──────────────────────────────────────────────────────────────────────── */
export default function HomePage() {
    const reduce = useReducedMotion();
    const heroV = reduce ? fadeOnly : riseUp;

    return (
        <div className="min-h-screen overflow-x-clip bg-canvas font-grotesk text-ink antialiased">
            {/* ── Pappersgrain ───────────────────────────────────────────── */}
            <div
                aria-hidden="true"
                className="pointer-events-none fixed inset-0 z-40 opacity-[0.04] mix-blend-multiply"
                style={{ backgroundImage: `url("${GRAIN}")` }}
            />

            {/* ── HEADER ─────────────────────────────────────────────────── */}
            <header className="sticky top-0 z-30 border-b border-line bg-canvas">
                <div className="mx-auto flex max-w-6xl items-center justify-between px-6 py-4 md:px-10">
                    <Link
                        to="/"
                        className="font-display text-xl font-medium tracking-tight text-ink focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-clay focus-visible:ring-offset-4 focus-visible:ring-offset-canvas"
                    >
                        ConstructAI
                    </Link>
                    <div className="flex items-center gap-7">
                        <a
                            href="#process"
                            className="hidden text-sm text-ink-soft transition-colors duration-150 hover:text-ink sm:block"
                        >
                            Hur det fungerar
                        </a>
                        <Link
                            to="/concept"
                            className="inline-flex items-center bg-ink px-4 py-2 font-grotesk text-sm font-semibold text-canvas transition-colors duration-200 ease-out-expo hover:bg-clay-deep focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-clay focus-visible:ring-offset-2 focus-visible:ring-offset-canvas"
                        >
                            Öppna verktyget
                        </Link>
                    </div>
                </div>
            </header>

            <main>
                {/* ── HERO ───────────────────────────────────────────────── */}
                <section className="mx-auto max-w-6xl overflow-x-clip px-6 pb-20 pt-14 md:px-10 md:pb-32 md:pt-24">
                    <div className="grid grid-cols-1 items-center gap-12 lg:grid-cols-[1.02fr_0.98fr] lg:gap-16">
                        {/* Vänster — text */}
                        <motion.div
                            initial="hidden"
                            animate="visible"
                            variants={{ visible: { transition: { staggerChildren: 0.09, delayChildren: 0.05 } } }}
                        >
                            <motion.div variants={heroV}>
                                <Kicker>AI-driven arkitektur</Kicker>
                            </motion.div>
                            <motion.h1
                                variants={heroV}
                                className="mt-5 font-display text-[clamp(2.9rem,6.4vw,5.2rem)] font-medium leading-[1.03] tracking-[-0.02em] text-ink"
                            >
                                Ord blir <em className="italic text-clay-deep">arkitektur</em>.
                            </motion.h1>
                            <motion.p
                                variants={heroV}
                                className="mt-6 max-w-[44ch] text-lg leading-relaxed text-ink-soft"
                            >
                                ConstructAI tar din beskrivning hela vägen: en konceptbild, en
                                tolkad planlösning, en strukturerad specifikation och en interaktiv
                                3D-modell du kan gå runt i.
                            </motion.p>
                            <motion.div
                                variants={heroV}
                                className="mt-9 flex flex-wrap items-center gap-x-7 gap-y-4"
                            >
                                <MagneticCTA to="/concept">Skapa ditt första hus</MagneticCTA>
                                <a
                                    href="#process"
                                    className="group inline-flex items-center gap-2 font-grotesk text-sm font-semibold text-ink transition-colors duration-150 hover:text-clay-deep focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-clay focus-visible:ring-offset-4 focus-visible:ring-offset-canvas"
                                >
                                    Se hur det fungerar
                                    <Arrow className="h-4 w-4 transition-transform duration-200 ease-out-expo group-hover:translate-x-0.5" />
                                </a>
                            </motion.div>
                        </motion.div>

                        {/* Höger — levande 3D-modell */}
                        <Reveal delay={0.15} className="relative">
                            <div
                                aria-hidden="true"
                                className="absolute -top-7 right-0 h-[70%] w-[78%] bg-sand"
                            />
                            <div className="relative aspect-[4/5] overflow-hidden border border-ink/15 bg-ink shadow-panel lg:aspect-[5/6]">
                                <Suspense fallback={<HeroSkeleton />}>
                                    <HeroHouse />
                                </Suspense>
                                <div className="absolute inset-x-0 bottom-0 flex items-center justify-between border-t border-canvas/10 bg-ink/85 px-4 py-2.5 backdrop-blur-sm">
                                    <span className="font-grotesk text-[11px] uppercase tracking-[0.16em] text-canvas/70">
                                        Genererad 3D-modell
                                    </span>
                                    <span className="font-grotesk text-[11px] uppercase tracking-[0.16em] text-canvas/50">
                                        Dra för att rotera
                                    </span>
                                </div>
                            </div>
                        </Reveal>
                    </div>
                </section>

                {/* ── PROCESS ────────────────────────────────────────────── */}
                <section id="process" className="scroll-mt-24 border-t border-line bg-canvas">
                    <div className="mx-auto max-w-6xl px-6 py-20 md:px-10 md:py-28">
                        <div className="grid grid-cols-1 gap-12 lg:grid-cols-[0.85fr_1.15fr] lg:gap-16">
                            {/* Rubrik */}
                            <Reveal>
                                <div className="lg:sticky lg:top-28">
                                    <Kicker>Processen</Kicker>
                                    <h2 className="mt-4 font-display text-[clamp(2rem,3.6vw,3.1rem)] font-medium leading-[1.05] tracking-[-0.015em] text-ink">
                                        Fyra steg från mening till modell
                                    </h2>
                                    <p className="mt-5 max-w-[40ch] leading-relaxed text-ink-soft">
                                        Varje steg är spårbart och bygger vidare på det förra. Du ser
                                        exakt hur huset växer fram.
                                    </p>
                                </div>
                            </Reveal>

                            {/* Steg */}
                            <div>
                                {STEPS.map((s, i) => (
                                    <Reveal key={s.n} delay={i * 0.06}>
                                        <div className="relative border-t border-line py-9 first:border-t-0 first:pt-0 md:py-11">
                                            <span
                                                aria-hidden="true"
                                                className="pointer-events-none absolute right-0 top-7 select-none font-display text-7xl font-medium leading-none text-ink/[0.06] md:text-8xl"
                                            >
                                                {s.n}
                                            </span>
                                            <div className="relative">
                                                <div className="font-grotesk text-[11px] font-semibold uppercase tracking-[0.18em] text-clay-deep">
                                                    {s.tag}
                                                </div>
                                                <h3 className="mt-2.5 font-display text-2xl font-medium text-ink md:text-[1.75rem]">
                                                    {s.t}
                                                </h3>
                                                <p className="mt-2.5 max-w-[52ch] leading-relaxed text-ink-soft">
                                                    {s.d}
                                                </p>
                                            </div>
                                        </div>
                                    </Reveal>
                                ))}
                            </div>
                        </div>
                    </div>
                </section>

                {/* ── STATEMENT ──────────────────────────────────────────── */}
                <section className="border-t border-line bg-sand">
                    <div className="mx-auto max-w-6xl px-6 py-20 md:px-10 md:py-28">
                        <Reveal>
                            <p className="max-w-[20ch] font-display text-[clamp(1.9rem,4vw,3.4rem)] font-medium leading-[1.12] tracking-[-0.015em] text-ink">
                                Samma beskrivning ger{" "}
                                <em className="italic text-clay-deep">samma hus</em>.
                            </p>
                            <p className="mt-6 max-w-[52ch] leading-relaxed text-ink-soft">
                                Varje modell härleds deterministiskt ur HouseSpec. Inget brus, inga
                                gissningar, fullt reproducerbart.
                            </p>
                        </Reveal>
                    </div>
                </section>

                {/* ── CTA ────────────────────────────────────────────────── */}
                <section className="border-t border-line bg-canvas">
                    <div className="mx-auto max-w-6xl px-6 py-20 md:px-10 md:py-24">
                        <Reveal>
                            <div className="bg-ink px-8 py-16 md:px-16 md:py-24">
                                <div className="max-w-[34ch]">
                                    <h2 className="font-display text-[clamp(2rem,3.6vw,3.2rem)] font-medium leading-[1.06] tracking-[-0.015em] text-canvas">
                                        Redo att se din idé ta form?
                                    </h2>
                                    <p className="mt-5 max-w-[44ch] leading-relaxed text-canvas/65">
                                        Öppna verktyget och gå från beskrivning till 3D-modell på
                                        några minuter.
                                    </p>
                                    <div className="mt-9">
                                        <MagneticCTA to="/concept" tone="invert">
                                            Öppna ConstructAI
                                        </MagneticCTA>
                                    </div>
                                </div>
                            </div>
                        </Reveal>
                    </div>
                </section>
            </main>

            {/* ── FOOTER ─────────────────────────────────────────────────── */}
            <footer className="border-t border-line bg-canvas">
                <div className="mx-auto max-w-6xl px-6 py-12 md:px-10">
                    <div className="flex flex-col gap-8 md:flex-row md:items-end md:justify-between">
                        <div>
                            <div className="font-display text-lg font-medium text-ink">
                                ConstructAI
                            </div>
                            <p className="mt-1.5 max-w-[34ch] text-sm leading-relaxed text-ink-soft">
                                Från beskrivning till byggbar 3D-modell.
                            </p>
                        </div>
                        <nav className="flex flex-wrap gap-x-7 gap-y-2">
                            <a
                                href="#process"
                                className="text-sm text-ink-soft transition-colors duration-150 hover:text-ink"
                            >
                                Hur det fungerar
                            </a>
                            <Link
                                to="/concept"
                                className="text-sm text-ink-soft transition-colors duration-150 hover:text-ink"
                            >
                                Skapa hus
                            </Link>
                        </nav>
                    </div>
                    <div className="mt-10 border-t border-line pt-6 font-grotesk text-xs uppercase tracking-[0.14em] text-faint">
                        © 2026 ConstructAI · Systemutvecklingsprojekt VT26
                    </div>
                </div>
            </footer>
        </div>
    );
}
