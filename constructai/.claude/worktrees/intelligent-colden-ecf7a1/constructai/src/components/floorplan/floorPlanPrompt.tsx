import { useState } from "react";

type Props = {
  disabled?: boolean;
  loading?: boolean;
  error?: string | null;

  defaultFloors?: number;
  defaultTargetAreaM2?: number;

  onGenerate: (args: { userPrompt: string; floors: number | null; targetAreaM2: number | null }) => void;
};

export default function FloorPlanPrompt({
  disabled,
  loading,
  error,
  defaultFloors = 2,
  defaultTargetAreaM2 = 140,
  onGenerate,
}: Props) {
  const [floors, setFloors] = useState<number>(defaultFloors);
  const [targetAreaM2, setTargetAreaM2] = useState<number>(defaultTargetAreaM2);
  const [userPrompt, setUserPrompt] = useState<string>("");

  return (
    <div className="space-y-3">
      <div className="grid grid-cols-3 gap-2">
        <div className="col-span-1">
          <label htmlFor="floor-count" className="text-xs text-slate-400">Våningar</label>
          <input
            id="floor-count"
            type="number"
            min={1}
            step={1}
            value={floors}
            onChange={(e) => setFloors(Math.max(1, Number(e.target.value) || 1))}
            className="mt-1 w-full rounded-lg bg-white/5 border border-white/10 px-3 py-2 text-sm outline-none focus:border-white/20"
            disabled={disabled || loading}
          />
        </div>

        <div className="col-span-2">
          <label htmlFor="target-area-m2" className="text-xs text-slate-400">Målarea (m²)</label>
          <input
            id="target-area-m2"
            type="number"
            min={20}
            step={1}
            value={targetAreaM2}
            onChange={(e) => setTargetAreaM2(Math.max(20, Number(e.target.value) || 20))}
            className="mt-1 w-full rounded-lg bg-white/5 border border-white/10 px-3 py-2 text-sm outline-none focus:border-white/20"
            disabled={disabled || loading}
          />
        </div>
      </div>

      <div>
        <label htmlFor="floorplan-prompt" className="text-xs text-slate-400">Planlösningsprompt</label>
        <textarea
          id="floorplan-prompt"
          value={userPrompt}
          onChange={(e) => setUserPrompt(e.target.value)}
          placeholder="Ex: 3 sovrum, öppen planlösning kök/vardagsrum, 2 badrum, tvättstuga, förvaring..."
          className="mt-1 w-full min-h-[110px] rounded-lg bg-white/5 border border-white/10 px-3 py-2 text-sm outline-none focus:border-white/20"
          disabled={disabled || loading}
        />
        <div className="mt-1 text-[11px] text-slate-500">
          Tips: skriv gärna antal rum, öppen/stängd plan, badrum, tvätt, trappa och förvaring.
        </div>
      </div>

      <div className="flex items-center gap-2">
        <button
          type="button"
          onClick={() =>
            onGenerate({
              userPrompt: userPrompt.trim(),
              floors: floors || null,
              targetAreaM2: targetAreaM2 || null,
            })
          }
          disabled={disabled || loading}
          className="rounded-xl px-4 py-2 text-sm font-semibold bg-white/10 border border-white/10 hover:bg-white/15 disabled:opacity-50"
        >
          {loading ? "Genererar..." : "Generera planlösning"}
        </button>

        <button
          type="button"
          onClick={() => setUserPrompt("")}
          disabled={disabled || loading}
          className="text-xs text-slate-400 hover:text-slate-200 disabled:opacity-50"
        >
          Rensa
        </button>
      </div>

      {error ? (
        <div className="text-sm text-red-300 bg-red-500/10 border border-red-500/20 rounded-lg px-3 py-2">
          {error}
        </div>
      ) : null}
    </div>
  );
}
