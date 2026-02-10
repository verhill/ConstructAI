
import { buildViewBox, centroid } from "./floorPlanUtils";

// ✅ Ändra importen om din typ ligger annorlunda
import type { FloorPlanSpec } from "../../domain/floorplan/floorPlanSpec";

type Props = {
  spec: FloorPlanSpec | null;
  activeFloorIndex: number;
  onActiveFloorIndexChange: (index: number) => void;
  selectedRoomId?: string;
  onSelectRoomId?: (roomId?: string) => void;
  heightPx?: number;
};

export default function FloorPlanViewer({
  spec,
  activeFloorIndex,
  onActiveFloorIndexChange,
  selectedRoomId,
  onSelectRoomId,
  heightPx = 320,
}: Props) {
  if (!spec?.levels?.length) {
    return (
      <div className="rounded-2xl border border-white/10 bg-white/5 p-3">
        <div
          className="flex items-center justify-center text-slate-400 text-sm"
          style={{ height: heightPx }}
        >
          Ingen planlösning ännu. Klicka “Generera planlösning”.
        </div>
      </div>
    );
  }

  const lvl = spec.levels[activeFloorIndex] ?? spec.levels[0];
  const viewBox = buildViewBox(lvl.widthM ?? 10, lvl.depthM ?? 10, 0.5);

  return (
    <div className="rounded-2xl border border-white/10 bg-white/5 p-3">
      {/* Floor tabs */}
      <div className="mb-2 flex flex-wrap items-center gap-2">
        <div className="text-xs text-slate-400">Våning:</div>

        <div className="flex flex-wrap gap-2">
          {spec.levels.map((x, idx) => (
            <button
              key={`${x.level}-${idx}`}
              onClick={() => onActiveFloorIndexChange(idx)}
              className={[
                "px-3 py-1 rounded-full text-xs border transition",
                idx === activeFloorIndex
                  ? "bg-white/15 border-white/20"
                  : "bg-transparent border-white/10 hover:bg-white/10",
              ].join(" ")}
              type="button"
            >
              {idx === 0 ? "Bottenvåning" : `Övervåning ${idx}`}
            </button>
          ))}
        </div>

        {onSelectRoomId ? (
          <button
            type="button"
            onClick={() => onSelectRoomId(undefined)}
            className="ml-auto text-xs text-slate-400 hover:text-slate-200"
          >
            Rensa markering
          </button>
        ) : null}
      </div>

      {/* SVG */}
      <svg
        width="100%"
        height={heightPx}
        viewBox={viewBox}
        preserveAspectRatio="xMidYMid meet"
        className="rounded-xl bg-slate-950/30"
      >
        {/* Rooms */}
        {lvl.rooms?.map((r: any) => {
          const isSelected = selectedRoomId && r.id === selectedRoomId;

          return (
            <polygon
              key={r.id}
              points={r.polygon.map((p: any) => `${p.xM},${p.yM}`).join(" ")}
              fill={isSelected ? "rgba(255,255,255,0.12)" : "rgba(255,255,255,0.06)"}
              stroke={isSelected ? "rgba(255,255,255,0.45)" : "rgba(255,255,255,0.12)"}
              strokeWidth={0.03}
              onClick={() => onSelectRoomId?.(r.id)}
              style={{ cursor: onSelectRoomId ? "pointer" : "default" }}
            />
          );
        })}

        {/* Walls */}
        {lvl.walls?.map((w: any) => (
          <line
            key={w.id}
            x1={w.a.xM}
            y1={w.a.yM}
            x2={w.b.xM}
            y2={w.b.yM}
            stroke={w.isExterior ? "rgba(255,255,255,0.85)" : "rgba(255,255,255,0.45)"}
            strokeWidth={w.isExterior ? 0.15 : 0.08}
            strokeLinecap="square"
          />
        ))}

        {/* Room labels */}
        {lvl.rooms?.map((r: any) => {
          const c = centroid(r.polygon);
          return (
            <text
              key={`${r.id}-label`}
              x={c.x}
              y={c.y}
              fontSize={0.35}
              textAnchor="middle"
              dominantBaseline="middle"
              fill="rgba(255,255,255,0.7)"
              pointerEvents="none"
            >
              {r.label}
            </text>
          );
        })}
      </svg>

      {/* Selected room info */}
      {selectedRoomId && lvl.rooms?.length ? (
        (() => {
          const room = lvl.rooms.find((x: any) => x.id === selectedRoomId);
          if (!room) return null;
          return (
            <div className="mt-3 rounded-xl border border-white/10 bg-white/5 p-3">
              <div className="text-sm font-semibold">{room.label}</div>
              <div className="mt-1 text-xs text-slate-400">
                Typ: {room.type} • Area: {room.areaM2 ?? "?"} m²
              </div>
            </div>
          );
        })()
      ) : null}
    </div>
  );
}
