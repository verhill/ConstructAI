import { type MouseEvent, useEffect, useRef, useState } from "react";

import type {
  FloorSvgLayoutMeta,
  FloorSvgLevel,
  FloorSvgRoomPanel,
} from "./domain/floorPlanSvg";

type SelectedRoom = {
  id: string;
  label: string;
  type: string;
  areaM2: number | null;
  areaRaw: string | null;
};

type Props = {
  svgFloors: FloorSvgLevel[] | null;
  roomData?: Record<string, FloorSvgRoomPanel> | null;
  layoutMeta?: FloorSvgLayoutMeta | null;
  rotation: number;
  heightPx?: number;
};

function normalizeRoomKey(value: string) {
  return value.trim().toLowerCase();
}

function getPanelData(
  roomData: Record<string, FloorSvgRoomPanel> | null | undefined,
  roomId: string | null,
): FloorSvgRoomPanel | null {
  if (!roomData || !roomId) return null;

  const direct = roomData[roomId];
  if (direct) return direct;

  const normalized = normalizeRoomKey(roomId);
  for (const [key, panel] of Object.entries(roomData)) {
    if (normalizeRoomKey(key) === normalized) return panel;
    if (panel?.id && normalizeRoomKey(panel.id) === normalized) return panel;
  }

  return null;
}

function getFallbackAreaLabel(room: SelectedRoom | null) {
  if (!room) return "—";
  if (room.areaRaw && room.areaRaw.trim().length > 0) return `${room.areaRaw.trim()} m2`;
  if (room.areaM2 !== null) return `${room.areaM2.toFixed(1)} m2`;
  return "—";
}

/**
 * Insets an axis-aligned polygon inward by T pixels.
 * Uses the CW inward-normal formula n = (−dy, dx) per edge (screen-space, y-down).
 * Works for both convex corners (exterior) and the concave inner corner of an L/U.
 */
function insetAxisAlignedPolygon(pointsStr: string, T: number): string {
  const coords = pointsStr.trim().split(/\s+/).map((p) => {
    const xy = p.split(",");
    return { x: Number(xy[0]), y: Number(xy[1]) };
  });
  const n = coords.length;
  return coords
    .map((curr, i) => {
      const prev = coords[(i - 1 + n) % n];
      const next = coords[(i + 1) % n];
      const d1x = Math.sign(curr.x - prev.x);
      const d1y = Math.sign(curr.y - prev.y);
      const d2x = Math.sign(next.x - curr.x);
      const d2y = Math.sign(next.y - curr.y);
      // CW inward normal: n = (−dy, dx)
      const n1x = -d1y;
      const n1y = d1x;
      const n2x = -d2y;
      const n2y = d2x;
      // Pick the non-zero component from each normal (right-angle corners)
      const ix = n1x !== 0 ? n1x * T : n2x * T;
      const iy = n1y !== 0 ? n1y * T : n2y * T;
      return `${curr.x + ix},${curr.y + iy}`;
    })
    .join(" ");
}

export default function FloorPlanViewer({
  svgFloors,
  roomData = null,
  layoutMeta = null,
  rotation,
  heightPx = 420,
}: Props) {
  const [activeFloorIndex, setActiveFloorIndex] = useState(0);
  const [selectedRoom, setSelectedRoom] = useState<SelectedRoom | null>(null);
  const [useSidePanelLayout, setUseSidePanelLayout] = useState(false);
  const layoutRef = useRef<HTMLDivElement | null>(null);
  const svgHostRef = useRef<HTMLDivElement | null>(null);

  const floors = svgFloors ?? [];
  const activeFloor = floors[activeFloorIndex] ?? floors[0] ?? null;
  const selectedPanel = getPanelData(roomData, selectedRoom?.id ?? null);

  // Nollställ våning och valt rum när en ny planlösning kommer in.
  // Görs under rendering i stället för i en effect för att undvika en extra renderingscykel.
  const [prevSvgFloors, setPrevSvgFloors] = useState(svgFloors);
  if (svgFloors !== prevSvgFloors) {
    setPrevSvgFloors(svgFloors);
    setActiveFloorIndex(0);
    setSelectedRoom(null);
  }

  useEffect(() => {
    const host = svgHostRef.current;
    if (!host) return;

    const svg = host.querySelector("svg");
    if (!(svg instanceof SVGSVGElement)) return;

    if (!svg.getAttribute("preserveAspectRatio")) {
      svg.setAttribute("preserveAspectRatio", "xMidYMid meet");
    }

    svg.style.display = "block";
    svg.style.width = "100%";
    svg.style.height = "auto";
    svg.style.maxWidth = "100%";
    svg.style.maxHeight = "100%";
    svg.style.margin = "0 auto";
    svg.style.transformBox = "view-box";

    // ── Wall geometry ─────────────────────────────────────────────────────
    const footprint = svg.querySelector("polygon.footprint");
    const fpPoints = footprint?.getAttribute("points") ?? "";

    // Wall thickness = 26 px. Inner polygon = outer polygon inset by wallT.
    const wallT = 26;
    const innerPoints = fpPoints ? insetAxisAlignedPolygon(fpPoints, wallT) : "";

    // Viewport dimensions for the full-rect cover path.
    const vbParts = (svg.getAttribute("viewBox") ?? "0 0 800 800").trim().split(/[\s,]+/);
    const W = parseFloat(vbParts[2]) || 800;
    const H = parseFloat(vbParts[3]) || 800;

    // Ensure <defs> exists.
    let defs = svg.querySelector("defs");
    if (!defs) {
      defs = document.createElementNS("http://www.w3.org/2000/svg", "defs");
      svg.insertBefore(defs, svg.firstChild);
    }

    // Hide the original footprint polygon stroke so it doesn't interfere.
    if (footprint) {
      footprint.setAttribute("stroke", "none");
      footprint.setAttribute("fill", "none");
    }

    // ── 1. Light interior floor fill ─────────────────────────────────────
    //    Uses the INNER polygon so the light floor stops exactly at the
    //    inner wall face. Inserted right after the background rect.
    svg.querySelector("[data-fp-fill]")?.remove();
    const bgRect = svg.querySelector("rect");
    if (bgRect && innerPoints) {
      const fill = document.createElementNS("http://www.w3.org/2000/svg", "polygon");
      fill.setAttribute("points", innerPoints);
      fill.setAttribute("fill", "#f5f1ec");
      fill.setAttribute("stroke", "none");
      fill.setAttribute("pointer-events", "none");
      fill.setAttribute("data-fp-fill", "1");
      bgRect.insertAdjacentElement("afterend", fill);
    }

    // ── 2. Interior wall borders between rooms ────────────────────────────
    svg.querySelector("style[data-cc-walls]")?.remove();
    const wallStyle = document.createElementNS("http://www.w3.org/2000/svg", "style");
    wallStyle.setAttribute("data-cc-walls", "1");
    wallStyle.textContent =
      ".room-shape { stroke: #2a2a2a !important; stroke-width: 12px !important; stroke-linejoin: miter !important; }";
    svg.appendChild(wallStyle);

    // ── 3. Remove leftovers from old rendering approaches ─────────────────
    svg.querySelector("[data-cc-ext]")?.remove();
    svg.querySelector("[data-fp-outline]")?.remove();
    svg.querySelector("[data-fp-wall]")?.remove();
    defs.querySelector("#cc-ext-mask")?.remove();

    // ── 4. ONE dark cover: full viewport rect − inner polygon ─────────────
    //    fill-rule=evenodd → fills everything EXCEPT inside the inner polygon.
    //    This means: exterior background + wall ring = single homogeneous dark
    //    area forming ONE clean L-shaped boundary. Drawn last (top z-order)
    //    so it cleanly erases any room-shape stroke that bleeds outside.
    if (innerPoints) {
      const toD = (pts: string) =>
        "M " + pts.trim().split(/\s+/).join(" L ") + " Z";

      const cover = document.createElementNS("http://www.w3.org/2000/svg", "path");
      cover.setAttribute(
        "d",
        `M 0,0 L ${W},0 L ${W},${H} L 0,${H} Z ${toD(innerPoints)}`,
      );
      cover.setAttribute("fill", "#2a2a2a");
      cover.setAttribute("fill-rule", "evenodd");
      cover.setAttribute("pointer-events", "none");
      cover.setAttribute("data-fp-wall", "1");
      svg.appendChild(cover);
    }
  }, [activeFloor?.svgContent]);

  useEffect(() => {
    const host = svgHostRef.current;
    if (!host) return;

    const roomNodes = Array.from(host.querySelectorAll("[data-room-id]"));
    for (const node of roomNodes) {
      node.classList.remove("selected");
    }

    if (!selectedRoom?.id) return;

    for (const node of roomNodes) {
      if (node.getAttribute("data-room-id") === selectedRoom.id) {
        node.classList.add("selected");
        break;
      }
    }
  }, [activeFloor?.svgContent, selectedRoom?.id]);

  useEffect(() => {
    const el = layoutRef.current;
    if (!el) return;

    const updateLayout = () => {
      // Viewer sits inside the right column on ConceptPage, so viewport breakpoints
      // are not enough. Switch layout based on actual container width instead.
      setUseSidePanelLayout(el.clientWidth >= 760);
    };

    updateLayout();

    if (typeof ResizeObserver === "undefined") {
      window.addEventListener("resize", updateLayout);
      return () => window.removeEventListener("resize", updateLayout);
    }

    const observer = new ResizeObserver(() => updateLayout());
    observer.observe(el);
    return () => observer.disconnect();
  }, []);

  function handleSvgClick(event: MouseEvent<HTMLDivElement>) {
    const target = event.target;
    if (!(target instanceof Element)) return;

    const roomEl = target.closest("[data-room-id]");
    if (!(roomEl instanceof Element)) return;

    const id = roomEl.getAttribute("data-room-id");
    if (!id) return;

    const label = roomEl.getAttribute("data-room-label") ?? "Okant rum";
    const type = roomEl.getAttribute("data-room-type") ?? "unknown";
    const areaRaw = roomEl.getAttribute("data-area-m2");
    const parsedArea = areaRaw === null ? Number.NaN : Number.parseFloat(areaRaw);

    setSelectedRoom({
      id,
      label,
      type,
      areaM2: Number.isFinite(parsedArea) ? parsedArea : null,
      areaRaw,
    });
  }

  if (!floors.length) {
    return (
      <div className="rounded-2xl border border-white/10 bg-white/5 p-3">
        <div
          className="flex items-center justify-center text-slate-400 text-sm"
          style={{ height: heightPx }}
        >
          Ingen planlosning an. Klicka &quot;Generera planlosning&quot;.
        </div>
      </div>
    );
  }

  const headerTitle = layoutMeta?.title?.trim() || "Planritning";
  const headerSubtitle =
    layoutMeta?.subtitle?.trim() || `${activeFloor?.label || "Plan"} • Interaktiv SVG`;
  const defaultPanelTitle = layoutMeta?.defaultPanelTitle?.trim() || "Planritning";
  const defaultPanelDescription =
    layoutMeta?.defaultPanelDescription?.trim() ||
    "Klicka pa ett rum i planritningen for att se detaljer om yta, funktion och material.";
  const defaultPanelStats = layoutMeta?.defaultPanelStats?.trim() || "";
  const hintText = layoutMeta?.hintText?.trim() || "Klicka pa ett rum";

  return (
    <div className="rounded-2xl border border-white/10 bg-white/5 p-3">
      <div className="mb-3 flex flex-wrap items-center gap-2">
        <div className="text-xs text-slate-400">Vaning:</div>

        <div className="flex flex-wrap gap-2">
          {floors.map((floor, idx) => (
            <button
              key={`${floor.level}-${idx}`}
              type="button"
              onClick={() => {
                setActiveFloorIndex(idx);
                setSelectedRoom(null);
              }}
              className={[
                "px-3 py-1 rounded-full text-xs border transition",
                idx === activeFloorIndex
                  ? "bg-white/15 border-white/20"
                  : "bg-transparent border-white/10 hover:bg-white/10",
              ].join(" ")}
            >
              {floor.label?.trim() || (idx === 0 ? "Bottenvaning" : `Overvaning ${idx}`)}
            </button>
          ))}
        </div>

        <button
          type="button"
          onClick={() => setSelectedRoom(null)}
          className="ml-auto text-xs text-slate-400 hover:text-slate-200"
        >
          Rensa markering
        </button>
      </div>

      <div
        ref={layoutRef}
        className="grid gap-4"
        style={{
          gridTemplateColumns: useSidePanelLayout ? "minmax(0,1fr) 320px" : "minmax(0,1fr)",
        }}
      >
        <div className="overflow-hidden rounded-2xl border border-[#d7d1c5] bg-[#f0ece4]">
          <div className="border-b border-[#d8d2c7] bg-[#2a2a2a] px-4 py-3 text-[#f0ece4]">
            <div className="font-serif text-xl tracking-[0.25em] uppercase">{headerTitle}</div>
            <div className="mt-1 text-[10px] tracking-[0.25em] uppercase text-[#b7ae9c]">
              {headerSubtitle}
            </div>
          </div>

          <div className="p-4">
            <div
              className="rounded-xl border border-[#ded9cf] bg-[#e8e4dc] p-2"
              style={{ minHeight: heightPx }}
            >
              <div className="flex h-full w-full items-center justify-center overflow-auto">
                <div
                  className="w-full transition-transform duration-200 ease-out"
                  style={{
                    transform: `rotate(${rotation}deg)`,
                    transformOrigin: "center center",
                  }}
                >
                  <div
                    ref={svgHostRef}
                    className="mx-auto max-w-full"
                    onClick={handleSvgClick}
                    dangerouslySetInnerHTML={{ __html: activeFloor?.svgContent ?? "" }}
                  />
                </div>
              </div>
            </div>

            <div className="mt-3 text-center text-[11px] tracking-[0.14em] text-[#9c9588] uppercase">
              {hintText}
            </div>
          </div>
        </div>

        <aside className={useSidePanelLayout ? "self-start sticky top-4" : "self-start"}>
          {!selectedRoom ? (
            <div className="overflow-hidden rounded-sm border border-[#ddd6ca] bg-white shadow-sm">
              <div className="border-l-4 border-[#c8b88a] px-5 py-5">
                <div className="font-serif text-2xl tracking-[0.14em] text-[#2a2a2a] uppercase">
                  {defaultPanelTitle}
                </div>
                <p className="mt-2 text-sm leading-6 text-[#7f786d]">{defaultPanelDescription}</p>
                {defaultPanelStats ? (
                  <p className="mt-4 text-xs leading-5 text-[#aaa294] whitespace-pre-line">
                    {defaultPanelStats}
                  </p>
                ) : null}
              </div>
            </div>
          ) : (
            <div className="overflow-hidden rounded-sm border border-[#ddd6ca] bg-white shadow-lg">
              <div
                className="relative px-5 py-5 text-[#f0ece4]"
                style={{ background: selectedPanel?.headerColor || "#8a7a50" }}
              >
                <button
                  type="button"
                  onClick={() => setSelectedRoom(null)}
                  className="absolute right-3 top-3 grid h-7 w-7 place-items-center rounded-full bg-white/20 text-xs text-white hover:bg-white/30"
                  aria-label="Stang panel"
                >
                  x
                </button>

                <div className="pr-8 font-serif text-2xl tracking-[0.14em] uppercase">
                  {selectedPanel?.title || selectedRoom.label}
                </div>
                <div className="mt-1 text-xs tracking-[0.16em] uppercase text-white/80">
                  {(selectedPanel?.area || getFallbackAreaLabel(selectedRoom)) +
                    (selectedPanel?.levelLabel ? ` • ${selectedPanel.levelLabel}` : "")}
                </div>
              </div>

              <div className="px-5 py-5">
                <div className="space-y-1">
                  {(selectedPanel?.details?.length
                    ? selectedPanel.details
                    : [
                        { label: "Yta", value: getFallbackAreaLabel(selectedRoom) },
                        { label: "Typ", value: selectedRoom.type },
                      ]
                  ).map((row, idx) => (
                    <div
                      key={`${row.label}-${idx}`}
                      className="flex items-center justify-between border-b border-[#f0ece4] py-2 text-xs"
                    >
                      <span className="text-[#8b8478] tracking-[0.12em] uppercase">{row.label}</span>
                      <span className="font-medium text-[#2a2a2a]">{row.value}</span>
                    </div>
                  ))}
                </div>

                {selectedPanel?.features?.length ? (
                  <div className="mt-4 flex flex-wrap gap-2">
                    {selectedPanel.features.map((feature, idx) => (
                      <span
                        key={`${feature}-${idx}`}
                        className="rounded-full bg-[#f5f0e8] px-2.5 py-1 text-[10px] text-[#6a5a3a]"
                      >
                        {feature}
                      </span>
                    ))}
                  </div>
                ) : null}

                {selectedPanel?.note ? (
                  <div className="mt-4 rounded-sm bg-[#f8f4ec] p-3 text-xs leading-5 text-[#7a6a50]">
                    {selectedPanel.note}
                  </div>
                ) : null}
              </div>
            </div>
          )}
        </aside>
      </div>
    </div>
  );
}
