import { useEffect, useState } from "react";
import { Link } from "react-router-dom";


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

        return () => {
            cancelled = true;
        };
    }, []);

    return (
        <div className="min-h-screen bg-slate-950 text-slate-100">
            {/* Background accents */}
            <div aria-hidden="true" className="pointer-events-none fixed inset-0 overflow-hidden">
                <div className="absolute -top-24 left-1/2 h-72 w-[46rem] -translate-x-1/2 rounded-full bg-blue-500/10 blur-3xl" />
                <div className="absolute top-40 right-[-10rem] h-72 w-[36rem] rounded-full bg-emerald-400/10 blur-3xl" />
                <div className="absolute bottom-[-8rem] left-[-10rem] h-72 w-[36rem] rounded-full bg-fuchsia-400/10 blur-3xl" />
            </div>

            {/* Top bar */}
            <header className="sticky top-0 z-20 border-b border-white/10 bg-slate-950/70 backdrop-blur">
                <div className="mx-auto flex w-full max-w-6xl items-center justify-between px-6 py-4">
                    <div className="flex items-center gap-3">
                        <div className="grid h-10 w-10 place-items-center rounded-xl border border-white/10 bg-white/5">
                            <span className="text-sm font-extrabold tracking-tight">CA</span>
                        </div>
                        <div className="leading-tight">
                            <div className="text-sm font-semibold">ConstructAI</div>
                            <div className="text-xs text-slate-400">AI-driven 3D husdesign</div>
                        </div>

                        {/* API status (koppling frontend ↔ backend) */}
                        <div className="ml-3 hidden items-center gap-2 rounded-full border border-white/10 bg-white/5 px-3 py-1 text-xs font-semibold text-slate-300 md:flex">
                            <span
                                className={[
                                    "h-2 w-2 rounded-full",
                                    loadingHealth ? "bg-slate-400/80" : healthError ? "bg-red-400/80" : "bg-emerald-400/80",
                                ].join(" ")}
                            />
                            {loadingHealth && <span>API: kontrollerar…</span>}
                            {!loadingHealth && healthError && <span>API: offline ({healthError})</span>}
                            {!loadingHealth && !healthError && (
                            <span>API: online{health?.service ? ` (${health.service})` : ""}</span>
                            )}
                        </div>
                    </div>

                    <nav className="hidden items-center gap-6 md:flex">
                        <a className="text-sm text-slate-300 hover:text-white" href="#flow">
                            Så fungerar det
                        </a>
                        <a className="text-sm text-slate-300 hover:text-white" href="#example">
                            Exempel
                        </a>
                        <a className="text-sm text-slate-300 hover:text-white" href="#principles">
                            Principer
                        </a>
                            <Link
                                to="/concept"
                                 className="inline-flex items-center justify-center rounded-xl bg-white px-5 py-3 text-sm font-bold text-slate-950 hover:bg-slate-200"
                                >
                                    Generera huskoncept
                            </Link>
                    </nav>

                    <button
                        type="button"
                        className="inline-flex items-center gap-2 rounded-xl border border-white/10 bg-white/5 px-4 py-2 text-sm font-semibold text-slate-200 hover:bg-white/10"
                        aria-label="Starta design (kommer snart)"
                        title="Kommer snart"
                    >
                        Starta design
                        <span className="rounded-lg bg-white/10 px-2 py-1 text-[11px] font-semibold text-slate-300">
                            snart
                        </span>
                    </button>
                </div>

                {/* Mobil: visa API-status under topbaren */}
                <div className="mx-auto w-full max-w-6xl px-6 pb-3 md:hidden">
                    <div className="inline-flex items-center gap-2 rounded-full border border-white/10 bg-white/5 px-3 py-1 text-xs font-semibold text-slate-300">
                        <span
                            className={[
                                "h-2 w-2 rounded-full",
                                loadingHealth ? "bg-slate-400/80" : healthError ? "bg-red-400/80" : "bg-emerald-400/80",
                            ].join(" ")}
                        />
                        {loadingHealth && <span>API: kontrollerar…</span>}
                        {!loadingHealth && healthError && <span>API: offline ({healthError})</span>}
                        {!loadingHealth && !healthError && <span>API: online</span>}
                    </div>
                </div>
            </header>

            {/* Hero */}
            <main className="relative">
                <section className="mx-auto w-full max-w-6xl px-6 pt-14 pb-10 md:pt-20">
                    <div className="grid items-start gap-10 md:grid-cols-2">
                        <div>
                            <div className="inline-flex items-center gap-2 rounded-full border border-white/10 bg-white/5 px-3 py-2 text-xs font-semibold text-slate-300">
                                <span className="h-2 w-2 rounded-full bg-emerald-400/80" />
                                Tydligt flöde: Input → HouseSpec → 3D
                            </div>

                            <h1 className="mt-5 text-4xl font-extrabold tracking-tight text-white md:text-5xl">
                                Välkommen till <span className="text-blue-300">ConstructAI</span>
                            </h1>

                            <p className="mt-4 text-base leading-relaxed text-slate-300 md:text-lg">
                                ConstructAI är byggt för att vara <span className="font-semibold text-slate-100">förutsägbart</span>.
                                Du beskriver huset du vill skapa. Systemet tar fram en{" "}
                                <span className="font-semibold text-slate-100">validerad specifikation</span> (HouseSpec).
                                Därefter skapas en{" "}
                                <span className="font-semibold text-slate-100">deterministisk 3D-modell</span> från specifikationen.
                            </p>

                            <div className="mt-7 grid gap-3 sm:grid-cols-3">
                                <div className="rounded-2xl border border-white/10 bg-white/5 p-4">
                                    <div className="text-xs font-semibold text-slate-400">Kontrakt</div>
                                    <div className="mt-1 text-sm font-bold text-white">HouseSpec (JSON)</div>
                                </div>
                                <div className="rounded-2xl border border-white/10 bg-white/5 p-4">
                                    <div className="text-xs font-semibold text-slate-400">Regler</div>
                                    <div className="mt-1 text-sm font-bold text-white">Validering</div>
                                </div>
                                <div className="rounded-2xl border border-white/10 bg-white/5 p-4">
                                    <div className="text-xs font-semibold text-slate-400">Resultat</div>
                                    <div className="mt-1 text-sm font-bold text-white">Interaktiv 3D</div>
                                </div>
                            </div>

                            <div className="mt-8 flex flex-wrap items-center gap-3">
                                <a
                                    href="#flow"
                                    className="inline-flex items-center justify-center rounded-xl bg-white px-5 py-3 text-sm font-bold text-slate-950 hover:bg-slate-200"
                                >
                                    Se exakt hur det fungerar
                                </a>
                                <a
                                    href="#example"
                                    className="inline-flex items-center justify-center rounded-xl border border-white/10 bg-white/5 px-5 py-3 text-sm font-semibold text-slate-200 hover:bg-white/10"
                                >
                                    Se ett konkret exempel
                                </a>
                            </div>
                        </div>

                        {/* Right panel: concrete pipeline */}
                        <div className="rounded-3xl border border-white/10 bg-white/5 p-5 shadow-[0_20px_80px_rgba(0,0,0,0.5)]">
                            <div className="flex items-center justify-between">
                                <div className="text-sm font-bold text-white">Pipeline (översikt)</div>
                                <div className="text-xs font-semibold text-slate-400">Input → Spec → 3D</div>
                            </div>

                            <div className="mt-4 space-y-4">
                                <div className="rounded-2xl border border-white/10 bg-slate-950/40 p-4">
                                    <div className="text-xs font-semibold text-slate-400">1) Användarens input</div>
                                    <pre className="mt-2 whitespace-pre-wrap text-xs leading-relaxed text-slate-200">
                                        {`Stil: modern
Våningar: 2
Mått: 12m x 8m
Tak: sadeltak
Balkong: ja`}
                                    </pre>
                                </div>

                                <div className="flex items-center justify-center text-slate-400">
                                    <span className="rounded-full border border-white/10 bg-white/5 px-3 py-1 text-xs font-semibold">
                                        AI tolkar + validerar
                                    </span>
                                </div>

                                <div className="rounded-2xl border border-white/10 bg-slate-950/40 p-4">
                                    <div className="text-xs font-semibold text-slate-400">2) HouseSpec (validerad)</div>
                                    <pre className="mt-2 whitespace-pre-wrap text-xs leading-relaxed text-slate-200">
                                        {`{
  "shape": { "width": 12, "depth": 8 },
  "floors": 2,
  "roof": { "type": "gable", "height": 3 },
  "features": { "balcony": true }
}`}
                                    </pre>
                                </div>

                                <div className="flex items-center justify-center text-slate-400">
                                    <span className="rounded-full border border-white/10 bg-white/5 px-3 py-1 text-xs font-semibold">
                                        Byggmotor genererar geometri
                                    </span>
                                </div>

                                <div className="rounded-2xl border border-white/10 bg-slate-950/40 p-4">
                                    <div className="text-xs font-semibold text-slate-400">3) Interaktiv 3D-vy</div>
                                    <div className="mt-2 rounded-2xl border border-white/10 bg-gradient-to-br from-white/5 to-white/0 p-4">
                                        <div className="grid h-32 place-items-center rounded-xl border border-white/10 bg-slate-950/30">
                                            <div className="text-center">
                                                <div className="text-sm font-bold text-white">3D-scenen renderas här</div>
                                                <div className="mt-1 text-xs text-slate-400">
                                                    Rotera • Zooma • Utforska i realtid
                                                </div>
                                            </div>
                                        </div>
                                        <div className="mt-3 text-xs text-slate-400">
                                            Viktigt: 3D byggs från HouseSpec som enda sanningskälla.
                                        </div>
                                    </div>
                                </div>
                            </div>

                            <div className="mt-5 flex flex-wrap gap-2">
                                <span className="rounded-full border border-emerald-400/20 bg-emerald-400/10 px-3 py-1 text-xs font-semibold text-emerald-200">
                                    Reproducerbart
                                </span>
                                <span className="rounded-full border border-white/10 bg-white/5 px-3 py-1 text-xs font-semibold text-slate-300">
                                    Testbart
                                </span>
                                <span className="rounded-full border border-white/10 bg-white/5 px-3 py-1 text-xs font-semibold text-slate-300">
                                    Tydligt
                                </span>
                            </div>
                        </div>
                    </div>
                </section>

                {/* Flow section */}
                <section id="flow" className="mx-auto w-full max-w-6xl px-6 py-12">
                    <div className="flex flex-col gap-3">
                        <h2 className="text-2xl font-extrabold tracking-tight text-white md:text-3xl">Så fungerar det</h2>
                        <p className="max-w-3xl text-slate-300">
                            Startsidan beskriver exakt den process användaren kommer att följa. Varje steg har ett tydligt resultat.
                            Inget steg är “magiskt” – det som händer är definierat och repeterbart.
                        </p>
                    </div>

                    <div className="mt-8 grid gap-4 md:grid-cols-2">
                        {[
                            {
                                n: "01",
                                t: "Du beskriver huset",
                                d:
                                    "Du anger mått, våningar, taktyp och valfria önskemål. Inputen är tydlig och strukturerad för att minimera feltolkning.",
                            },
                            {
                                n: "02",
                                t: "AI skapar en specifikation (HouseSpec)",
                                d:
                                    "Systemet tolkar din input och genererar en HouseSpec (JSON) som beskriver husets form och komponenter.",
                            },
                            {
                                n: "03",
                                t: "Specen valideras",
                                d:
                                    "HouseSpec kontrolleras mot schema och regler. Om något är ogiltigt visas ett konkret fel med vad som behöver ändras.",
                            },
                            {
                                n: "04",
                                t: "3D byggs deterministiskt",
                                d:
                                    "Frontend bygger 3D-modellen från HouseSpec. Samma HouseSpec ger alltid samma 3D-resultat.",
                            },
                            {
                                n: "05",
                                t: "Du itererar",
                                d:
                                    "När du ändrar input genereras en ny HouseSpec och 3D uppdateras. Du kan alltid förstå varför modellen ser ut som den gör.",
                            },
                            {
                                n: "06",
                                t: "Resultat och export (senare steg)",
                                d:
                                    "När pipeline är stabil kan HouseSpec användas som underlag för vidare utveckling: dokumentation, export eller fortsatta justeringar.",
                            },
                        ].map((s) => (
                            <article key={s.n} className="rounded-3xl border border-white/10 bg-white/5 p-6">
                                <div className="flex items-start justify-between gap-4">
                                    <div className="text-sm font-extrabold text-blue-200">{s.n}</div>
                                    <div className="h-px flex-1 bg-white/10 mt-3" />
                                </div>
                                <h3 className="mt-3 text-lg font-bold text-white">{s.t}</h3>
                                <p className="mt-2 text-sm leading-relaxed text-slate-300">{s.d}</p>
                            </article>
                        ))}
                    </div>
                </section>

                {/* Example */}
                <section id="example" className="mx-auto w-full max-w-6xl px-6 py-12">
                    <div className="rounded-3xl border border-white/10 bg-gradient-to-br from-white/5 to-white/0 p-8">
                        <h2 className="text-2xl font-extrabold tracking-tight text-white md:text-3xl">Exempel: från mening till modell</h2>
                        <p className="mt-3 max-w-3xl text-slate-300">
                            Här ser du ett konkret exempel på hur användarens beskrivning blir en validerad specifikation som sedan blir 3D.
                        </p>

                        <div className="mt-6 grid gap-4 md:grid-cols-3">
                            <div className="rounded-2xl border border-white/10 bg-slate-950/40 p-5">
                                <div className="text-xs font-semibold text-slate-400">Input</div>
                                <p className="mt-2 text-sm text-slate-200">
                                    “En modern villa i två plan, 12×8 meter, sadeltak och en balkong på framsidan.”
                                </p>
                            </div>

                            <div className="rounded-2xl border border-white/10 bg-slate-950/40 p-5">
                                <div className="text-xs font-semibold text-slate-400">HouseSpec (kort)</div>
                                <pre className="mt-2 whitespace-pre-wrap text-xs leading-relaxed text-slate-200">
                                    {`width: 12
depth: 8
floors: 2
roof: gable
balcony: true`}
                                </pre>
                            </div>

                            <div className="rounded-2xl border border-white/10 bg-slate-950/40 p-5">
                                <div className="text-xs font-semibold text-slate-400">3D-resultat</div>
                                <p className="mt-2 text-sm text-slate-200">
                                    Modellen genereras utifrån specifikationen och kan roteras/zoomas. Om du ändrar mått eller taktyp byggs en ny modell.
                                </p>
                            </div>
                        </div>
                    </div>
                </section>

                {/* Principles */}
                <section id="principles" className="mx-auto w-full max-w-6xl px-6 pb-16 pt-6">
                    <div className="grid gap-4 md:grid-cols-3">
                        {[
                            {
                                t: "Tydlighet före “magik”",
                                d: "Användaren ska alltid förstå vad som händer och varför.",
                            },
                            {
                                t: "Specen är sanningen",
                                d: "HouseSpec är kontraktet mellan AI och 3D-motorn.",
                            },
                            {
                                t: "Reproducerbarhet",
                                d: "Samma input/spec ger samma visuella resultat – lätt att testa och förbättra.",
                            },
                        ].map((p) => (
                            <div key={p.t} className="rounded-3xl border border-white/10 bg-white/5 p-6">
                                <h3 className="text-base font-bold text-white">{p.t}</h3>
                                <p className="mt-2 text-sm leading-relaxed text-slate-300">{p.d}</p>
                            </div>
                        ))}
                    </div>
                </section>
            </main>

            {/* Footer */}
            <footer className="border-t border-white/10 bg-slate-950/60">
                <div className="mx-auto flex w-full max-w-6xl flex-col gap-2 px-6 py-8 md:flex-row md:items-center md:justify-between">
                    <div>
                        <div className="text-sm font-semibold text-white">ConstructAI</div>
                        <div className="text-xs text-slate-400">Systemutvecklingsprojekt VT26</div>
                    </div>
                    <div className="text-xs text-slate-500">
                        Den här startsidan är avsiktligt enkel: den finns för att eliminera tvivel om hur appen fungerar.
                    </div>
                </div>
            </footer>
        </div>
    );
}
