/** @type {import('tailwindcss').Config} */
export default {
    content: [
        "./index.html",
        "./src/**/*.{js,ts,jsx,tsx}",
    ],
    theme: {
        extend: {
            // Additive only — named families/colors scoped to the homepage so the
            // rest of the app keeps its existing defaults.
            colors: {
                // Warm "paper" editorial palette (OKLCH). Never #000 / #fff.
                // <alpha-value> keeps opacity modifiers (e.g. text-ink/20) working.
                canvas: "oklch(0.948 0.011 78 / <alpha-value>)",
                paper: "oklch(0.972 0.008 80 / <alpha-value>)",
                sand: "oklch(0.915 0.014 76 / <alpha-value>)",
                ink: "oklch(0.23 0.014 60 / <alpha-value>)",
                "ink-soft": "oklch(0.44 0.014 62 / <alpha-value>)",
                faint: "oklch(0.51 0.013 65 / <alpha-value>)",
                line: "oklch(0.86 0.012 76 / <alpha-value>)",
                clay: "oklch(0.55 0.13 47 / <alpha-value>)",
                "clay-deep": "oklch(0.47 0.115 45 / <alpha-value>)",
            },
            fontFamily: {
                display: ['"Fraunces"', "Georgia", "Cambria", "serif"],
                grotesk: ['"Hanken Grotesk"', "system-ui", "-apple-system", "Segoe UI", "sans-serif"],
            },
            transitionTimingFunction: {
                "out-expo": "cubic-bezier(0.16, 1, 0.3, 1)",
                "out-quart": "cubic-bezier(0.25, 1, 0.5, 1)",
            },
            boxShadow: {
                // Soft, wide, tinted toward ink. No neon glow.
                panel: "0 2px 6px oklch(0.23 0.014 60 / 0.05), 0 28px 60px -28px oklch(0.23 0.014 60 / 0.28)",
                "panel-sm": "0 1px 3px oklch(0.23 0.014 60 / 0.06), 0 12px 30px -18px oklch(0.23 0.014 60 / 0.2)",
            },
        },
    },
    plugins: [],
};
