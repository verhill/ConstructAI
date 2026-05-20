import { Suspense, useMemo, type ReactElement } from "react";
import { Canvas } from "@react-three/fiber";
import { OrbitControls, Sky } from "@react-three/drei";
import * as THREE from "three";
import type {
  HouseGeometry3D,
  Roof3D,
  RoofType,
  Volume3D,
  Door3D,
  Patio3D,
  Window3D,
} from "../../domain/model3d/houseGeometry";

// ─── Sun direction shared by Sky + DirectionalLight ───────────────────────────
// Sun from upper-right-back so front-left camera view is well-lit
const SUN: [number, number, number] = [15, 20, 10];

// ─── Helper: hex → THREE.Color ────────────────────────────────────────────────
function hex(color: string): THREE.Color {
  try {
    return new THREE.Color(color);
  } catch {
    return new THREE.Color("#cccccc");
  }
}

// ─── Footprint shapes (normalized 0..1 coords, then scaled) ──────────────────
type Pt = [number, number];

function getFootprintPoints(shapeKey: string): Pt[] {
  switch (shapeKey.toLowerCase()) {
    case "lshape":
      // Wide strip at FRONT (z=0.575..1, full width) + narrow wing at BACK-RIGHT (z=0..0.575, x=0.5..1)
      // CCW verified: shoelace sum = 1.425 > 0
      return [
        [0, 0.575], [0.5, 0.575], [0.5, 0],
        [1, 0], [1, 1], [0, 1],
      ];
    case "ushape":
      return [
        [0, 0], [1, 0], [1, 1],
        [0.667, 1], [0.667, 0.4], [0.333, 0.4],
        [0.333, 1], [0, 1],
      ];
    case "square":
      return [[0, 0], [1, 0], [1, 1], [0, 1]];
    default:
      return [[0, 0], [1, 0], [1, 1], [0, 1]];
  }
}

// ─── Decompose complex footprints into rectangular sub-volumes ────────────────
// Each volume has a centre (cx,cz) in world space (origin = building centre).
interface RectVolume {
  cx: number;
  cz: number;
  width: number;
  depth: number;
}

function decomposeToRectVolumes(shapeKey: string, W: number, D: number): RectVolume[] {
  switch (shapeKey.toLowerCase()) {
    case "lshape": {
      // Coordinate note: getFootprintPoints uses z_normalized where 0=front (+D/2 in world)
      // and 1=back (-D/2 in world), because ExtrudeGeometry+rotateX(-PI/2) maps pz→world Z=-pz.
      //
      // Full-width BACK section  (z_norm=0.575..1  → world Z  −0.075D … −0.5D)
      // Front-right WING         (z_norm=0..0.575  → world Z  +0.5D  … −0.075D, x right half)
      const frontDepth = 0.425 * D;  // depth of back section  (1 - 0.575)*D
      const backDepth  = 0.575 * D;  // depth of front-right wing
      const wingWidth  = W * 0.5;
      return [
        // [0] Back section: full width, negative Z (behind centre)
        { cx: 0,     cz: -(D / 2 - frontDepth / 2), width: W,        depth: frontDepth },
        // [1] Front-right wing: right half, positive Z (toward camera)
        { cx: W / 4, cz:   D / 2 - backDepth / 2,   width: wingWidth, depth: backDepth  },
      ];
    }
    case "ushape": {
      // U-shape: full-width bottom + left wing + right wing
      // Normalized split at z=0.4 → world z = -0.1*D
      const botDepth = 0.4 * D;
      const wingDepth = 0.6 * D;
      const wingWidth = W / 3;
      const wingCZ = -D / 2 + botDepth + wingDepth / 2;
      return [
        { cx: 0,      cz: -D / 2 + botDepth / 2, width: W,         depth: botDepth },
        { cx: -W / 3, cz: wingCZ,                  width: wingWidth, depth: wingDepth },
        { cx:  W / 3, cz: wingCZ,                  width: wingWidth, depth: wingDepth },
      ];
    }
    default:
      return [{ cx: 0, cz: 0, width: W, depth: D }];
  }
}

// ─── Supplement facades: auto-generate windows for any side that has none ─────
function supplementFacades(
  facades: Record<string, Window3D[]>,
  floors: number,
  footprint = "rectangle",
): Record<string, Window3D[]> {
  const result: Record<string, Window3D[]> = { ...facades };
  // For complex footprints only supplement the front face — other faces may be in the void/notch area
  const isComplex = ["lshape", "ushape"].includes(footprint.toLowerCase());
  const isLShape = footprint.toLowerCase() === "lshape";

  for (const side of ["front", "back", "left", "right"] as const) {
    // lshape exposed exterior faces: front (wing), left (back section), right (full depth)
    // ushape: supplement front only (other faces may be in the notch area)
    if (isComplex && side !== "front" && !(isLShape && (side === "left" || side === "right" || side === "back"))) continue;
    if (result[side] && result[side].length > 0) continue;

    // Back facade: mirror front windows horizontally — more realistic than generic defaults.
    // The back has the same structural openings as the front, just flipped left↔right.
    if (side === "back" && result["front"] && result["front"].length > 0) {
      result["back"] = result["front"].map((w) => ({ ...w, xRel: 1 - w.xRel }));
      continue;
    }

    const windows: Window3D[] = [];
    for (let floor = 1; floor <= floors; floor++) {
      if (side === "front" && floor === 1) {
        // Two flanking windows beside the door
        windows.push({ xRel: 0.22, yFloor: 1, widthRel: 0.14, heightRel: 0.45 });
        windows.push({ xRel: 0.78, yFloor: 1, widthRel: 0.14, heightRel: 0.45 });
      } else {
        const count = side === "back" ? 3 : 2;
        for (let i = 0; i < count; i++) {
          windows.push({
            xRel: (i + 1) / (count + 1),
            yFloor: floor,
            widthRel: 0.13,
            heightRel: 0.45,
          });
        }
      }
    }
    result[side] = windows;
  }

  return result;
}

// ─── Canvas cladding texture builder ─────────────────────────────────────────
// Returns a CanvasTexture with board lines / brick pattern on a base color.
function buildCladdingTexture(
  baseColor: string,
  lineColor: string,
  type: string,
): THREE.CanvasTexture {
  const CW = 256, CH = 512;
  const canvas = document.createElement("canvas");
  canvas.width = CW;
  canvas.height = CH;
  const ctx = canvas.getContext("2d")!;

  ctx.fillStyle = `#${new THREE.Color(baseColor).getHexString()}`;
  ctx.fillRect(0, 0, CW, CH);

  if (type === "vertical_cladding") {
    const sp = 24;
    ctx.strokeStyle = `rgba(0,0,0,0.20)`;
    ctx.lineWidth = 2;
    for (let x = sp; x < CW; x += sp) {
      ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, CH); ctx.stroke();
    }
    ctx.strokeStyle = `rgba(255,255,255,0.08)`;
    ctx.lineWidth = 1;
    for (let x = sp; x < CW; x += sp) {
      ctx.beginPath(); ctx.moveTo(x + 2, 0); ctx.lineTo(x + 2, CH); ctx.stroke();
    }
  } else if (type === "horizontal_cladding") {
    const sp = 26;
    ctx.strokeStyle = `rgba(0,0,0,0.18)`;
    ctx.lineWidth = 2;
    for (let y = sp; y < CH; y += sp) {
      ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(CW, y); ctx.stroke();
    }
  } else if (type === "brick") {
    const bH = 30, bW = 90, mort = 4;
    const mortHex = `#${new THREE.Color(lineColor).getHexString()}`;
    ctx.strokeStyle = mortHex;
    ctx.lineWidth = mort;
    for (let row = 0; row * bH < CH; row++) {
      const off = (row % 2) * (bW / 2);
      for (let x = -bW + off; x < CW + bW; x += bW) {
        ctx.strokeRect(x + mort, row * bH + mort, bW - mort * 2, bH - mort * 2);
      }
    }
  }

  const tex = new THREE.CanvasTexture(canvas);
  tex.wrapS = THREE.RepeatWrapping;
  tex.wrapT = THREE.RepeatWrapping;
  return tex;
}

// ─── Facade material with optional cladding texture ──────────────────────────
interface FacadeBodyMatProps {
  color: string;
  facadeMaterial?: string;
  trimColor: string;
  W: number;
  H: number;
}

function FacadeBodyMat({ color, facadeMaterial, trimColor, W, H }: FacadeBodyMatProps) {
  const tex = useMemo(() => {
    if (!facadeMaterial || facadeMaterial === "plaster") return null;
    const t = buildCladdingTexture(color, trimColor, facadeMaterial);
    t.repeat.set(Math.max(0.5, W / 1.5), Math.max(0.5, H / 1.5));
    return t;
  }, [color, facadeMaterial, trimColor, W, H]);

  return tex
    ? <meshStandardMaterial map={tex} roughness={0.85} metalness={0.0} />
    : <meshStandardMaterial color={hex(color)} roughness={0.85} metalness={0.0} />;
}

// ─── Shared PBR material helpers ──────────────────────────────────────────────
function RoofMat({ color }: { color: string }) {
  return <meshStandardMaterial color={hex(color)} roughness={0.9} metalness={0.0} side={THREE.DoubleSide} />;
}

function TrimMat({ color }: { color: string }) {
  return <meshStandardMaterial color={hex(color)} roughness={0.3} metalness={0.05} />;
}

function GlassMat() {
  return (
    <meshStandardMaterial
      color={new THREE.Color("#a8c8d8")}
      roughness={0.05}
      metalness={0.1}
      transparent
      opacity={0.6}
    />
  );
}

function ConcreteMat({ color }: { color: string }) {
  return <meshStandardMaterial color={hex(color)} roughness={0.95} metalness={0.0} />;
}

// ─── Window frame + glass ────────────────────────────────────────────────────
interface WindowGroupProps {
  spanW: number;
  winH: number;
  frameColor: string;
}

function WindowGroup({ spanW, winH, frameColor }: WindowGroupProps) {
  const wd = 0.09;
  const ft = Math.max(0.04, Math.min(0.08, spanW * 0.09));

  return (
    <group>
      <mesh position={[0, winH / 2 + ft / 2, 0]} castShadow>
        <boxGeometry args={[spanW + ft * 2, ft, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      <mesh position={[0, -(winH / 2 + ft / 2), 0]} castShadow>
        <boxGeometry args={[spanW + ft * 2, ft, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      <mesh position={[-(spanW / 2 + ft / 2), 0, 0]} castShadow>
        <boxGeometry args={[ft, winH + ft * 2, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      <mesh position={[spanW / 2 + ft / 2, 0, 0]} castShadow>
        <boxGeometry args={[ft, winH + ft * 2, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      <mesh position={[0, 0, -0.02]}>
        <boxGeometry args={[spanW - ft * 0.5, winH - ft * 0.5, 0.04]} />
        <GlassMat />
      </mesh>
    </group>
  );
}

// ─── Building body ────────────────────────────────────────────────────────────

function RectBuildingBody({ geometry }: { geometry: HouseGeometry3D }) {
  const { building, materials } = geometry;
  const W = building.widthM;
  const D = building.depthM;
  const H = building.floors * building.floorHeightM;
  // Walls start at Y=0; basementM is handled by Foundation component
  return (
    <mesh position={[0, H / 2, 0]} castShadow receiveShadow>
      <boxGeometry args={[W, H, D]} />
      <FacadeBodyMat
        color={materials.facadeColor}
        facadeMaterial={materials.facadeMaterial}
        trimColor={materials.trimColor}
        W={W}
        H={H}
      />
    </mesh>
  );
}

function ExtrudedBuildingBody({ geometry }: { geometry: HouseGeometry3D }) {
  const { building, materials } = geometry;
  const W = building.widthM;
  const D = building.depthM;
  const H = building.floors * building.floorHeightM;

  const shape = useMemo(() => {
    const pts = getFootprintPoints(building.footprint);
    const s = new THREE.Shape();
    pts.forEach(([x, z], i) => {
      const px = (x - 0.5) * W;
      const pz = (z - 0.5) * D;
      if (i === 0) s.moveTo(px, pz);
      else s.lineTo(px, pz);
    });
    s.closePath();
    return s;
  }, [building.footprint, W, D]);

  const geom = useMemo(() => {
    const g = new THREE.ExtrudeGeometry(shape, { depth: H, bevelEnabled: false });
    g.rotateX(-Math.PI / 2);
    return g;
  }, [shape, H]);

  // Walls start at Y=0
  return (
    <mesh geometry={geom} castShadow receiveShadow position={[0, 0, 0]}>
      <meshStandardMaterial color={hex(materials.facadeColor)} roughness={0.85} metalness={0.0} />
    </mesh>
  );
}

function BuildingBody({ geometry }: { geometry: HouseGeometry3D }) {
  const fp = geometry.building.footprint.toLowerCase();
  if (fp === "rectangle" || fp === "square") {
    return <RectBuildingBody geometry={geometry} />;
  }
  return <ExtrudedBuildingBody geometry={geometry} />;
}

// ─── Floor separator bands ────────────────────────────────────────────────────
function FloorBands({ geometry }: { geometry: HouseGeometry3D }) {
  const { building, materials } = geometry;

  const bandH = 0.12;
  const protrusion = 0.08;
  const W = building.widthM + protrusion;
  const D = building.depthM + protrusion;

  const shape = useMemo(() => {
    const pts = getFootprintPoints(building.footprint);
    const s = new THREE.Shape();
    pts.forEach(([x, z], i) => {
      const px = (x - 0.5) * W;
      const pz = (z - 0.5) * D;
      if (i === 0) s.moveTo(px, pz);
      else s.lineTo(px, pz);
    });
    s.closePath();
    return s;
  }, [building.footprint, W, D]);

  const geom = useMemo(() => {
    const g = new THREE.ExtrudeGeometry(shape, { depth: bandH, bevelEnabled: false });
    g.rotateX(-Math.PI / 2);
    return g;
  }, [shape, bandH]);

  if (building.floors < 2) return null;

  return (
    <>
      {Array.from({ length: building.floors - 1 }, (_, i) => {
        // Bands at each floor boundary; walls now start at Y=0
        const y = (i + 1) * building.floorHeightM - bandH / 2;
        return (
          <mesh key={i} geometry={geom} position={[0, y, 0]} castShadow receiveShadow>
            <TrimMat color={materials.trimColor} />
          </mesh>
        );
      })}
    </>
  );
}

// ─── Foundation slab — ALWAYS present ────────────────────────────────────────
// Ground slab: top face at Y=0, extends down SLAB_H metres (below ground).
// Visible basement wall: Y=0 up to basementM (if basementM > 0).
// NOTE: BuildingBody walls always start at Y=0 (no basementM offset applied
// to the walls themselves — basementM only lifts the visible foundation wall).
const FOUNDATION_SLAB_H = 0.3;

function Foundation({ geometry }: { geometry: HouseGeometry3D }) {
  const { building, materials } = geometry;
  // Slab footprint is slightly wider than the walls to show a ledge
  const W = building.widthM * 1.03;
  const D = building.depthM * 1.03;
  const bH = building.basementM;

  const footprintShape = useMemo(() => {
    const pts = getFootprintPoints(building.footprint);
    const s = new THREE.Shape();
    pts.forEach(([x, z], i) => {
      const px = (x - 0.5) * W;
      const pz = (z - 0.5) * D;
      if (i === 0) s.moveTo(px, pz);
      else s.lineTo(px, pz);
    });
    s.closePath();
    return s;
  }, [building.footprint, W, D]);

  // Ground slab geometry (0.3 m thick below Y=0)
  const slabGeom = useMemo(() => {
    const g = new THREE.ExtrudeGeometry(footprintShape, {
      depth: FOUNDATION_SLAB_H,
      bevelEnabled: false,
    });
    g.rotateX(-Math.PI / 2);
    return g;
  }, [footprintShape]);

  // Basement wall geometry (visible above ground when basementM > 0)
  const basementGeom = useMemo(() => {
    if (!bH || bH <= 0) return null;
    const g = new THREE.ExtrudeGeometry(footprintShape, {
      depth: bH,
      bevelEnabled: false,
    });
    g.rotateX(-Math.PI / 2);
    return g;
  }, [footprintShape, bH]);

  return (
    <>
      {/* Ground slab: top at Y=0, extends to Y=-FOUNDATION_SLAB_H */}
      <mesh
        geometry={slabGeom}
        position={[0, -FOUNDATION_SLAB_H, 0]}
        castShadow
        receiveShadow
      >
        <ConcreteMat color={materials.foundationColor} />
      </mesh>

      {/* Visible basement/plinth wall above ground */}
      {basementGeom && (
        <mesh geometry={basementGeom} position={[0, 0, 0]} castShadow receiveShadow>
          <ConcreteMat color={materials.foundationColor} />
        </mesh>
      )}
    </>
  );
}

// ─── L-shape valley roof geometry ────────────────────────────────────────────
// Two gable sections (main bar + wing) sharing equal ridge height → seamless
// L-shaped silhouette.  Both sections use the same pitch (tanP); wRH is capped
// to mRH so the ridges sit at the same elevation.
//
// Valley line (projected XZ): x + z = mFZ   →  h = wallH + tanP × x
//   terminates at  valX = min(mD/2, W/4),  valZ = mFZ − valX
//
// Junction uses four faces — both valley and outer hip are exactly 45°:
//   hipX = eRX − mD2  →  hip crease (hipX,mCZ)→(eRX,mFZ) has |ΔX|=|ΔZ|=mD2 = 45°
//   • Junction fill   : inner-corner → valley-top → wing-ridge-base  (wing slope plane)
//   • Ridge cap       : valley-top   → hipX-ridge → wing-ridge-base  (flat at mRH)
//   • Hip slope       : wing-ridge-base → hipX-ridge → outer-corner  (45° hip face)
//   • Front slope R   : split at hipX so hip-slope edge is properly closed
//
// Each tri() call appends unique vertices → computeVertexNormals gives
// per-face (flat) normals → sharp visible ridges, no "merged" look.
function buildLShapeRoofGeometry(
  W: number,
  D: number,
  wallH: number,
  oh: number,
  tanP: number,
): THREE.BufferGeometry {
  // ── Dimensions ──────────────────────────────────────────────────────────
  const mD2 = 0.2125 * D;          // main bar half-span  (= mD/2 = 0.425D/2)
  const mCZ = -(0.2875 * D);       // main ridge Z
  const mFZ = -(0.075 * D);        // junction Z  (= mCZ + mD2)
  const mBZ = -(0.5 * D);          // main back Z
  const wCX = 0.25 * W;            // wing ridge X  (= (W/2)/2)
  const wFZ =  0.5 * D;            // wing front Z

  // ── Pitch-based ridge heights ────────────────────────────────────────────
  const mRH = wallH + tanP * mD2;  // main bar ridge apex
  const wRH = mRH;                  // wing ridge apex — equal height for seamless junction

  // ── Valley top ───────────────────────────────────────────────────────────
  // Terminates at whichever ridge the valley line reaches first.
  const valX = Math.min(mD2, wCX);
  const valZ = mFZ - valX;          // on the main front slope
  const valH = wallH + tanP * valX; // = mRH if valX=mD2, = wRH if valX=wCX

  // ── Eave positions (exterior edges get overhang; junction edges don't) ──
  const eLX  = -(W / 2 + oh);
  const eRX  =   W / 2 + oh;
  const eBZ  = mBZ - oh;
  const eFZm = mFZ + oh;   // main front-left overhang (exterior, x ≤ 0 side)
  const eFZw = wFZ + oh;   // wing front overhang
  const eLXw = -oh;        // wing left overhang
  // hipX = eRX - mD2 → hip crease (hipX,mCZ)→(eRX,mFZ) has |ΔX|=|ΔZ|=mD2 → exactly 45°
  const hipX = eRX - mD2; // outer 45° hip end on the main ridge

  // ── Triangle builder (unique vertices per call → flat normals at ridges) ─
  type V = [number, number, number];
  const pts: number[] = [];
  const ix:  number[] = [];

  function tri(a: V, b: V, c: V) {
    const base = pts.length / 3;
    pts.push(...a, ...b, ...c);
    ix.push(base, base + 1, base + 2);
  }
  function quad(a: V, b: V, c: V, d: V) { tri(a, b, c); tri(a, c, d); }

  // ── Main bar ─────────────────────────────────────────────────────────────
  // Back slope (full width)
  quad(
    [eLX, wallH, eBZ],  [eRX, wallH, eBZ],
    [eRX, mRH,  mCZ],  [eLX, mRH,  mCZ],
  );
  // Left gable (full triangle, exterior overhang on front)
  tri(
    [eLX, wallH, eBZ],
    [eLX, mRH,  mCZ],
    [eLX, wallH, eFZm],
  );
  // Front slope — left of valley (left exterior eave → inner corner → valley top → ridge)
  quad(
    [eLX, wallH, eFZm],  [0,    wallH, mFZ],
    [valX, valH, valZ],  [eLX,  mRH,  mCZ],
  );
  // Front slope — right of valley, left part (inner corner → hip end)
  quad(
    [0,    wallH, mFZ],  [hipX, wallH, mFZ],
    [hipX, mRH,  mCZ],  [valX, valH, valZ],
  );
  // Front slope — right of valley, right part (hip end → outer corner).
  // Ordering C→hipX_eave→E→D puts the C→E diagonal inside this quad so the hip
  // slope below can share that edge → clean 45° hip crease from the outer corner.
  quad(
    [hipX, mRH,  mCZ],  [hipX, wallH, mFZ],
    [eRX,  wallH, mFZ], [eRX,  mRH,  mCZ],
  );
  // Right gable — partial: from back Z to junction Z only
  tri(
    [eRX, wallH, eBZ],
    [eRX, mRH,  mCZ],
    [eRX, wallH, mFZ],
  );

  // ── Wing ─────────────────────────────────────────────────────────────────
  // Left slope — fan from inner corner (all triangles on wing-slope plane y=wallH+tanP·x)
  // valX,valH,valZ = valley top, which lies on this plane (wallH+tanP·mD2 = mRH ✓)
  // Integrating the valley fill into this slope makes both the valley fill and
  // the left slope share the same normal → clean bright fill, no spike artefact.
  //
  // Triangle 1: junction fill (inner corner → valley top → wing back ridge)
  tri(
    [0,    wallH, mFZ],
    [valX, valH,  valZ],
    [wCX,  wRH,  mFZ],
  );
  // Ridge cap: flat face at ridge height — valley top → hip end → wing ridge base.
  //   hipX = eRX - mD2, so both the valley ((0,mFZ)→(mD2,mCZ)) and the hip
  //   ((hipX,mCZ)→(eRX,mFZ)) are exactly 45° → clean 90° inner + outer junction.
  tri(
    [valX, valH, valZ],   // valley top  (mD2, mRH, mCZ)
    [hipX, mRH,  mCZ],   // hip end on main ridge  (= eRX - mD2)
    [wCX,  wRH,  mFZ],   // wing ridge base
  );
  // Hip slope: proper 45° hip from hip end + wing ridge base down to outer corner eave.
  //   Edge (hipX,mCZ)→(eRX,mFZ) is shared with the front-slope-right right part above
  //   → no hole, sharp visible 45° crease from the outer corner.
  tri(
    [wCX,  wRH,  mFZ],   // wing ridge base
    [hipX, mRH,  mCZ],   // hip end on main ridge
    [eRX,  wallH, mFZ],  // outer corner eave
  );
  // Triangle 2: left slope back half (inner corner → wing back ridge → wing front ridge)
  tri(
    [0,    wallH, mFZ],
    [wCX,  wRH,  mFZ],
    [wCX,  wRH,  eFZw],
  );
  // Triangle 3: left slope front half (inner corner → wing front ridge → front-left eave)
  tri(
    [0,    wallH, mFZ],
    [wCX,  wRH,  eFZw],
    [eLXw, wallH, eFZw],
  );
  // Front gable
  tri(
    [eLXw, wallH, eFZw],
    [eRX,  wallH, eFZw],
    [wCX,  wRH,  eFZw],
  );
  // Right slope
  quad(
    [wCX,  wRH,  eFZw],  [wCX,  wRH,  mFZ],
    [eRX,  wallH, mFZ],  [eRX,  wallH, eFZw],
  );

  const g = new THREE.BufferGeometry();
  g.setAttribute("position", new THREE.BufferAttribute(new Float32Array(pts), 3));
  g.setIndex(new THREE.BufferAttribute(new Uint16Array(ix), 1));
  g.computeVertexNormals();
  return g;
}

function LShapeRoofMesh({
  W, D, wallH, roof, roofColor,
}: {
  W: number; D: number; wallH: number; roof: Roof3D; roofColor: string;
}) {
  const oh   = Math.max(0, roof.overhangM ?? 0);
  const tanP = Math.tan(Math.max(roof.pitchDeg ?? 30, 5) * Math.PI / 180);
  const geom = useMemo(
    () => buildLShapeRoofGeometry(W, D, wallH, oh, tanP),
    [W, D, wallH, oh, tanP],
  );
  return <mesh geometry={geom} castShadow><RoofMat color={roofColor} /></mesh>;
}

// ─── Gabled roof panel helper — shared vertex BufferGeometry ──────────────────
// Builds a single-mesh gabled roof for one rectangular volume.
// All vertices are in world space; no parent group transform needed.
function buildGabledRoofGeometry(
  cx: number, cz: number,
  W: number, D: number,
  wallH: number,
  ridgeH: number,
  oh: number,
  isLongitudinal: boolean,
): THREE.BufferGeometry {
  const halfW = W / 2;
  const halfD = D / 2;
  const eW = halfW + oh;
  const eD = halfD + oh;
  const ridge = wallH + ridgeH;

  let verts: Float32Array;
  let idx: Uint16Array;

  if (isLongitudinal) {
    // Ridge along X; eaves at Z=±eD; gable ends at X=±eW
    verts = new Float32Array([
      // Front slope (quad, eave at Z=+eD)
      cx - eW, wallH,  cz + eD,
      cx + eW, wallH,  cz + eD,
      cx + eW, ridge,  cz,
      cx - eW, ridge,  cz,
      // Back slope (quad, eave at Z=-eD)
      cx + eW, wallH,  cz - eD,
      cx - eW, wallH,  cz - eD,
      cx - eW, ridge,  cz,
      cx + eW, ridge,  cz,
      // Left gable triangle at X=cx-eW
      cx - eW, wallH,  cz - eD,
      cx - eW, wallH,  cz + eD,
      cx - eW, ridge,  cz,
      // Right gable triangle at X=cx+eW
      cx + eW, wallH,  cz + eD,
      cx + eW, wallH,  cz - eD,
      cx + eW, ridge,  cz,
    ]);
    idx = new Uint16Array([
      0, 1, 2,  0, 2, 3,
      4, 5, 6,  4, 6, 7,
      8, 9, 10,
      11, 12, 13,
    ]);
  } else {
    // Ridge along Z; eaves at X=±eW; gable ends at Z=±eD
    verts = new Float32Array([
      // Left slope (quad, eave at X=-eW)
      cx,      ridge,  cz - eD,
      cx,      ridge,  cz + eD,
      cx - eW, wallH,  cz + eD,
      cx - eW, wallH,  cz - eD,
      // Right slope (quad, eave at X=+eW)
      cx,      ridge,  cz + eD,
      cx,      ridge,  cz - eD,
      cx + eW, wallH,  cz - eD,
      cx + eW, wallH,  cz + eD,
      // Front gable triangle at Z=cz+eD
      cx - eW, wallH,  cz + eD,
      cx + eW, wallH,  cz + eD,
      cx,      ridge,  cz + eD,
      // Back gable triangle at Z=cz-eD
      cx + eW, wallH,  cz - eD,
      cx - eW, wallH,  cz - eD,
      cx,      ridge,  cz - eD,
    ]);
    idx = new Uint16Array([
      0, 1, 2,  0, 2, 3,
      4, 5, 6,  4, 6, 7,
      8, 9, 10,
      11, 12, 13,
    ]);
  }

  const g = new THREE.BufferGeometry();
  g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  g.computeVertexNormals();
  return g;
}

// ─── Roof mesh ────────────────────────────────────────────────────────────────
interface RoofMeshProps {
  W: number;
  D: number;
  wallH: number;
  roof: Roof3D;
  roofColor: string;
  cx?: number;
  cz?: number;
}

function SingleRoofMesh({
  W, D, wallH, roof, roofColor, cx = 0, cz = 0,
}: RoofMeshProps) {
  const ridgeH = roof.ridgeHeightM;
  const oh = Math.max(0, roof.overhangM ?? 0);
  const mat = <RoofMat color={roofColor} />;
  const isLong = roof.ridgeDirection === "longitudinal" ||
    (roof.ridgeDirection !== "transverse" && W >= D);

  const halfW = W / 2 + oh;
  const halfD = D / 2 + oh;

  const geom = useMemo(() => {
    switch (roof.type as RoofType) {
      case "flat": {
        // Flat roof as a thin box; built separately below
        return null;
      }
      case "shed": {
        const highH = wallH + ridgeH;
        const verts = new Float32Array([
          cx - halfW, wallH,  cz + halfD,
          cx + halfW, wallH,  cz + halfD,
          cx + halfW, highH,  cz - halfD,
          cx - halfW, highH,  cz - halfD,
        ]);
        const idx = new Uint16Array([0, 1, 2, 0, 2, 3]);
        const g = new THREE.BufferGeometry();
        g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
        g.setIndex(new THREE.BufferAttribute(idx, 1));
        g.computeVertexNormals();
        return g;
      }
      case "hip": {
        // Use at least 30% of the eave span as ridge — prevents pure-pyramid look on square footprints
        const ridgeLen = isLong
          ? Math.max(W * 0.3, halfW - halfD)
          : Math.max(D * 0.3, halfD - halfW);
        const ridge = wallH + ridgeH;

        let verts: Float32Array;
        let idx: Uint16Array;

        if (isLong) {
          verts = new Float32Array([
            cx - halfW, wallH,          cz + halfD,
            cx + halfW, wallH,          cz + halfD,
            cx + ridgeLen, ridge,        cz,
            cx - ridgeLen, ridge,        cz,
            cx + halfW, wallH,          cz - halfD,
            cx - halfW, wallH,          cz - halfD,
            cx - ridgeLen, ridge,        cz,
            cx + ridgeLen, ridge,        cz,
            cx - halfW, wallH,          cz + halfD,
            cx - halfW, wallH,          cz - halfD,
            cx - ridgeLen, ridge,        cz,
            cx + halfW, wallH,          cz - halfD,
            cx + halfW, wallH,          cz + halfD,
            cx + ridgeLen, ridge,        cz,
          ]);
          idx = new Uint16Array([
            0, 1, 2,  0, 2, 3,
            4, 5, 6,  4, 6, 7,
            8, 9, 10,
            11, 12, 13,
          ]);
        } else {
          verts = new Float32Array([
            cx - halfW, wallH,          cz + halfD,
            cx + halfW, wallH,          cz + halfD,
            cx,         ridge,          cz + ridgeLen,
            cx + halfW, wallH,          cz - halfD,
            cx - halfW, wallH,          cz - halfD,
            cx,         ridge,          cz - ridgeLen,
            cx - halfW, wallH,          cz - halfD,
            cx - halfW, wallH,          cz + halfD,
            cx,         ridge,          cz + ridgeLen,
            cx,         ridge,          cz - ridgeLen,
            cx + halfW, wallH,          cz + halfD,
            cx + halfW, wallH,          cz - halfD,
            cx,         ridge,          cz - ridgeLen,
            cx,         ridge,          cz + ridgeLen,
          ]);
          idx = new Uint16Array([
            0, 1, 2,
            3, 4, 5,
            6, 7, 8,  6, 8, 9,
            10, 11, 12, 10, 12, 13,
          ]);
        }

        const g = new THREE.BufferGeometry();
        g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
        g.setIndex(new THREE.BufferAttribute(idx, 1));
        g.computeVertexNormals();
        return g;
      }

      default: // gabled
        return buildGabledRoofGeometry(cx, cz, W, D, wallH, ridgeH, oh, isLong);
    }
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [cx, cz, W, D, wallH, ridgeH, oh, roof.type, isLong]);

  if (roof.type === "flat") {
    // Position slab so its BOTTOM face sits exactly at wallH (centre = wallH + half-thickness)
    return (
      <mesh
        position={[cx, wallH + 0.125, cz]}
        castShadow
        receiveShadow
      >
        <boxGeometry args={[W + oh * 2, 0.25, D + oh * 2]} />
        {mat}
      </mesh>
    );
  }

  if (!geom) return null;
  return <mesh geometry={geom} castShadow>{mat}</mesh>;
}

// ─── Footprint slab — thin roof plane following any footprint shape ───────────
interface FootprintSlabProps {
  footprint: string;
  W: number;
  D: number;
  wallH: number;
  thickness: number;
  roofColor: string;
}

function FootprintSlab({ footprint, W, D, wallH, thickness, roofColor }: FootprintSlabProps) {
  const shape = useMemo(() => {
    const pts = getFootprintPoints(footprint);
    const s = new THREE.Shape();
    pts.forEach(([x, z], i) => {
      const px = (x - 0.5) * W;
      const pz = (z - 0.5) * D;
      if (i === 0) s.moveTo(px, pz);
      else s.lineTo(px, pz);
    });
    s.closePath();
    return s;
  }, [footprint, W, D]);

  const geom = useMemo(() => {
    const g = new THREE.ExtrudeGeometry(shape, { depth: thickness, bevelEnabled: false });
    g.rotateX(-Math.PI / 2);
    return g;
  }, [shape, thickness]);

  return (
    <mesh geometry={geom} position={[0, wallH, 0]} castShadow receiveShadow>
      <meshStandardMaterial color={hex(roofColor)} roughness={0.9} metalness={0.0} side={THREE.DoubleSide} />
    </mesh>
  );
}

// ─── Roof dispatcher: per-volume roofs for L/U shapes ─────────────────────────
function Roof({ geometry }: { geometry: HouseGeometry3D }) {
  const { building, roof, materials } = geometry;
  const wallH = building.floors * building.floorHeightM;
  const fp = building.footprint.toLowerCase();
  const oh = Math.max(0, roof.overhangM ?? 0);

  if (fp === "rectangle" || fp === "square") {
    return (
      <SingleRoofMesh
        W={building.widthM}
        D={building.depthM}
        wallH={wallH}
        roof={roof}
        roofColor={materials.roofColor}
      />
    );
  }

  // For L/U shapes:
  // 1. A thin slab following the exact footprint covers the top completely and fills the
  //    inner-corner valley gap between the two pitched sub-volumes.
  // 2. Two pitched roof meshes sit on top for the gabled/hip profile.
  const slabW = building.widthM + oh * 2;
  const slabD = building.depthM + oh * 2;

  if (roof.type === "flat") {
    // Flat roof: just the slab, no pitched peaks
    return (
      <FootprintSlab
        footprint={fp}
        W={slabW}
        D={slabD}
        wallH={wallH + 0.125}
        thickness={0.25}
        roofColor={materials.roofColor}
      />
    );
  }

  // L-shape: one unified valley-roof mesh (proper valley junction)
  if (fp === "lshape") {
    return (
      <LShapeRoofMesh
        W={building.widthM}
        D={building.depthM}
        wallH={wallH}
        roof={roof}
        roofColor={materials.roofColor}
      />
    );
  }

  const subVolumes = decomposeToRectVolumes(fp, building.widthM, building.depthM);

  return (
    <>
      {/* Thin base slab at eave level — ensures full footprint is covered */}
      <FootprintSlab
        footprint={fp}
        W={slabW}
        D={slabD}
        wallH={wallH}
        thickness={0.12}
        roofColor={materials.roofColor}
      />
      {/* Pitched roof surfaces per rectangular sub-volume */}
      {subVolumes.map((sv, i) => (
        <SingleRoofMesh
          key={i}
          W={sv.width}
          D={sv.depth}
          wallH={wallH}
          roof={roof}
          roofColor={materials.roofColor}
          cx={sv.cx}
          cz={sv.cz}
        />
      ))}
    </>
  );
}

// ─── Facade windows ───────────────────────────────────────────────────────────
function resolveFrameColor(facadeMaterial: string | undefined, trimColor: string): string {
  return facadeMaterial === "vertical_cladding" ? "#c8a96e" : trimColor;
}

interface FacadeWindowsProps {
  geometry: HouseGeometry3D;
  facadeKey: string;
  wallYBase?: number;   // bottom of walls, default 0
  volumeOffsetX?: number;
  volumeOffsetZ?: number;
  volumeW?: number;
  volumeD?: number;
}

function FacadeWindowsMesh({
  geometry,
  facadeKey,
  wallYBase = 0,
  volumeOffsetX = 0,
  volumeOffsetZ = 0,
  volumeW,
  volumeD,
}: FacadeWindowsProps) {
  const { building, materials, facades } = geometry;
  const W = volumeW ?? building.widthM;
  const D = volumeD ?? building.depthM;
  const fH = building.floorHeightM;
  const wd = 0.01; // inset offset to avoid z-fighting
  const frameColor = resolveFrameColor(materials.facadeMaterial, materials.trimColor);

  // Use supplemented facades so all sides always have windows
  const allFacades = useMemo(
    () => supplementFacades(facades, building.floors, building.footprint),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [facades, building.floors, building.footprint],
  );

  const windows = allFacades[facadeKey];
  if (!windows || windows.length === 0) return null;

  return (
    <>
      {windows.map((win, i) => {
        const winH = win.heightRel * fH;
        // Window vertical centre: floor base + sill offset
        const floorBase = wallYBase + (win.yFloor - 1) * fH;
        const winY = Math.max(winH / 2 + 0.05, floorBase + fH * 0.4);

        let px = volumeOffsetX;
        let pz = volumeOffsetZ;
        let rotY = 0;
        let spanW = 0;

        switch (facadeKey) {
          case "front":
            px = volumeOffsetX + (win.xRel - 0.5) * W;
            pz = volumeOffsetZ + D / 2 + wd;
            spanW = win.widthRel * W;
            break;
          case "back":
            px = volumeOffsetX + (0.5 - win.xRel) * W;
            pz = volumeOffsetZ - D / 2 - wd;
            rotY = Math.PI; // face outward (-Z direction)
            spanW = win.widthRel * W;
            break;
          case "left":
            px = volumeOffsetX - W / 2 - wd;
            pz = volumeOffsetZ + (win.xRel - 0.5) * D;
            rotY = -Math.PI / 2; // face outward (-X direction)
            spanW = win.widthRel * D;
            break;
          case "right":
            px = volumeOffsetX + W / 2 + wd;
            pz = volumeOffsetZ + (0.5 - win.xRel) * D;
            rotY = Math.PI / 2;
            spanW = win.widthRel * D;
            break;
          default:
            return null;
        }

        return (
          <group
            key={`${facadeKey}-w${i}`}
            position={[px, winY, pz]}
            rotation={[0, rotY, 0]}
          >
            <WindowGroup spanW={spanW} winH={winH} frameColor={frameColor} />
          </group>
        );
      })}
    </>
  );
}

// ─── Secondary volume components ──────────────────────────────────────────────
interface VolumeProps {
  vol: Volume3D;
  materials: HouseGeometry3D["materials"];
}

function VolumeBody({ vol, materials }: VolumeProps) {
  const H = vol.floors * vol.floorHeightM;
  return (
    <mesh position={[vol.offsetX, H / 2, vol.offsetZ]} castShadow receiveShadow>
      <boxGeometry args={[vol.widthM, H, vol.depthM]} />
      <FacadeBodyMat
        color={materials.facadeColor}
        facadeMaterial={materials.facadeMaterial}
        trimColor={materials.trimColor}
        W={vol.widthM}
        H={H}
      />
    </mesh>
  );
}

function VolumeRoof({ vol, materials }: VolumeProps) {
  const wallH = vol.floors * vol.floorHeightM;
  return (
    <SingleRoofMesh
      W={vol.widthM}
      D={vol.depthM}
      wallH={wallH}
      roof={vol.roof}
      roofColor={materials.roofColor}
      cx={vol.offsetX}
      cz={vol.offsetZ}
    />
  );
}

function VolumeWindows({ vol, materials }: VolumeProps) {
  const fH = vol.floorHeightM;
  const wd = 0.01;
  const frameColor = resolveFrameColor(materials.facadeMaterial, materials.trimColor);
  // Do NOT supplement secondary volumes — only render windows explicitly defined
  // by the backend. Supplementing all 4 sides causes windows to float on shared/inner
  // faces where no real wall is exposed.
  const results: ReactElement[] = [];

  for (const facadeKey of ["front", "back", "left", "right"] as const) {
    const windows = vol.facades?.[facadeKey];
    if (!windows || windows.length === 0) continue;

    windows.forEach((win, i) => {
      const winH = win.heightRel * fH;
      const floorBase = (win.yFloor - 1) * fH;
      const winY = Math.max(winH / 2 + 0.05, floorBase + fH * 0.4);

      let px = vol.offsetX;
      let pz = vol.offsetZ;
      let rotY = 0;
      let spanW = 0;

      switch (facadeKey) {
        case "front":
          px = vol.offsetX + (win.xRel - 0.5) * vol.widthM;
          pz = vol.offsetZ + vol.depthM / 2 + wd;
          spanW = win.widthRel * vol.widthM;
          break;
        case "back":
          px = vol.offsetX + (0.5 - win.xRel) * vol.widthM;
          pz = vol.offsetZ - vol.depthM / 2 - wd;
          spanW = win.widthRel * vol.widthM;
          break;
        case "left":
          px = vol.offsetX - vol.widthM / 2 - wd;
          pz = vol.offsetZ + (win.xRel - 0.5) * vol.depthM;
          rotY = Math.PI / 2;
          spanW = win.widthRel * vol.depthM;
          break;
        case "right":
          px = vol.offsetX + vol.widthM / 2 + wd;
          pz = vol.offsetZ + (0.5 - win.xRel) * vol.depthM;
          rotY = Math.PI / 2;
          spanW = win.widthRel * vol.depthM;
          break;
      }

      results.push(
        <group
          key={`${vol.id}-${facadeKey}-w${i}`}
          position={[px, winY, pz]}
          rotation={[0, rotY, 0]}
        >
          <WindowGroup spanW={spanW} winH={winH} frameColor={frameColor} />
        </group>,
      );
    });
  }

  return <>{results}</>;
}

// ─── Ground ───────────────────────────────────────────────────────────────────
function Ground() {
  return (
    <mesh rotation={[-Math.PI / 2, 0, 0]} position={[0, 0, 0]} receiveShadow>
      <planeGeometry args={[120, 120]} />
      <meshPhysicalMaterial color="#4a7c3f" roughness={1.0} metalness={0.0} envMapIntensity={0.1} />
    </mesh>
  );
}

// ─── Door — always on front face (lowest Z), bottom at Y=0 ───────────────────
function DoorMesh({ door, geometry }: { door: Door3D; geometry: HouseGeometry3D }) {
  const { building, materials } = geometry;
  const W = building.widthM;
  const D = building.depthM;
  const INSET = 0.01;
  const ft = 0.06;
  const dW = door.widthM;
  const dH = door.heightM;
  // Bottom of door at Y=0, center at Y=dH/2
  const centerY = dH / 2;

  const frameColor = resolveFrameColor(materials.facadeMaterial, materials.trimColor);

  // For L-shape: door belongs on the main section's inner front face (the notch face at Z ≈ -0.075D).
  // For all other footprints: front face at Z = +D/2.
  const fp = building.footprint.toLowerCase();
  let px: number;
  let pz: number;
  if (fp === "lshape") {
    // Inner face Z = -D/2 + frontDepth  (frontDepth = 0.425*D, matching decomposeToRectVolumes)
    const frontDepth = 0.425 * D;
    pz = -D / 2 + frontDepth + INSET;
    // Map door.xRel to the right quarter of the left half [-W/4, 0] — close to the 90° corner.
    // xRel=0 → -W/4, xRel=1 → 0 (at the junction). Keeps door near the corner as intended.
    px = (door.xRel - 1) * W / 4;
  } else {
    px = (door.xRel - 0.5) * W;
    pz = D / 2 + INSET;
  }

  return (
    <group position={[px, centerY, pz]}>
      {/* Top header */}
      <mesh position={[0, dH / 2 + ft / 2, 0]} castShadow>
        <boxGeometry args={[dW + ft * 2, ft, 0.12]} />
        <TrimMat color={frameColor} />
      </mesh>
      {/* Left jamb */}
      <mesh position={[-(dW / 2 + ft / 2), 0, 0]} castShadow>
        <boxGeometry args={[ft, dH, 0.12]} />
        <TrimMat color={frameColor} />
      </mesh>
      {/* Right jamb */}
      <mesh position={[dW / 2 + ft / 2, 0, 0]} castShadow>
        <boxGeometry args={[ft, dH, 0.12]} />
        <TrimMat color={frameColor} />
      </mesh>
      {/* Door panel */}
      <mesh position={[0, 0, -0.02]} castShadow>
        <boxGeometry args={[dW - ft * 0.5, dH - ft * 0.5, 0.06]} />
        <meshStandardMaterial color={hex(frameColor)} roughness={0.35} metalness={0.05} />
      </mesh>
    </group>
  );
}

// ─── Patio / terrace slab ─────────────────────────────────────────────────────
function PatioMesh({ patio, geometry }: { patio: Patio3D; geometry: HouseGeometry3D }) {
  const { building } = geometry;
  const W = building.widthM;
  const D = building.depthM;
  const thickness = 0.14;
  const halfT = thickness / 2;

  let pw = patio.widthM, pd = patio.depthM, px = 0, pz = 0;
  const fp = building.footprint.toLowerCase();
  switch (patio.wall) {
    case "back":  pz = -(D / 2 + pd / 2); break;
    case "left":  px = -(W / 2 + pd / 2); [pw, pd] = [pd, pw]; break;
    case "right": px =  (W / 2 + pd / 2); [pw, pd] = [pd, pw]; break;
    default:
      if (fp === "lshape") {
        // Align patio with door: inner front face, biased toward the 90° junction corner
        const frontDepth = 0.425 * D;
        pz = -D / 2 + frontDepth + pd / 2;
        px = -(W / 8); // matches door mapping at xRel=0.5 → (0.5-1)*W/4 = -W/8
      } else {
        pz = D / 2 + pd / 2;
      }
  }

  return (
    <mesh position={[px, halfT, pz]} receiveShadow castShadow>
      <boxGeometry args={[pw, thickness, pd]} />
      <meshStandardMaterial color="#b0a080" roughness={0.9} metalness={0.0} />
    </mesh>
  );
}

// ─── Validation ───────────────────────────────────────────────────────────────
function validateGeometry(geometry: HouseGeometry3D): void {
  const { building, roof } = geometry;
  const wallH = building.floors * building.floorHeightM;
  const ridgeTop = wallH + roof.ridgeHeightM;

  if (ridgeTop <= wallH) {
    console.warn("[House3D] Roof ridge is NOT above wall tops. ridgeTop:", ridgeTop, "wallH:", wallH);
  }

  const minSlabY = -(FOUNDATION_SLAB_H + 0.01);
  if (building.basementM < 0) {
    console.warn("[House3D] basementM < 0 detected:", building.basementM);
  }

  const supplemented = supplementFacades(geometry.facades, building.floors, building.footprint);
  for (const side of ["front", "back", "left", "right"]) {
    if (!supplemented[side] || supplemented[side].length === 0) {
      console.warn(`[House3D] No windows on ${side} face after supplement.`);
    }
  }

  // Validate no window bottom below Y=0
  for (const [side, wins] of Object.entries(supplemented)) {
    for (const win of wins) {
      const winH = win.heightRel * building.floorHeightM;
      const floorBase = (win.yFloor - 1) * building.floorHeightM;
      const winBottom = Math.max(winH / 2 + 0.05, floorBase + building.floorHeightM * 0.4) - winH / 2;
      if (winBottom < minSlabY) {
        console.warn(`[House3D] Window on ${side} floor ${win.yFloor} bottom below slab: Y=${winBottom}`);
      }
    }
  }
}

// ─── House scene ──────────────────────────────────────────────────────────────
function HouseScene({ geometry }: { geometry: HouseGeometry3D }) {
  const volumes = geometry.volumes ?? [];

  // Run validation once in dev
  useMemo(() => {
    if (import.meta.env.DEV) {
      validateGeometry(geometry);
    }
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [geometry]);

  return (
    <>
      <Sky
        sunPosition={SUN}
        turbidity={5}
        rayleigh={1.2}
        mieCoefficient={0.004}
        mieDirectionalG={0.85}
      />

      <ambientLight intensity={0.6} />
      <hemisphereLight color="#c8dae8" groundColor="#7a6850" intensity={0.35} />
      <directionalLight
        position={SUN}
        intensity={2.2}
        castShadow
        shadow-mapSize-width={2048}
        shadow-mapSize-height={2048}
        shadow-camera-far={80}
        shadow-camera-left={-30}
        shadow-camera-right={30}
        shadow-camera-top={30}
        shadow-camera-bottom={-30}
        shadow-bias={-0.0003}
      />
      <directionalLight position={[-8, 10, 12]} intensity={0.5} />

      <Ground />

      {/* Foundation slab (always) + basement wall (if basementM > 0) */}
      <Foundation geometry={geometry} />

      {/* Main building walls + floor bands + per-volume roofs */}
      <BuildingBody geometry={geometry} />
      <FloorBands geometry={geometry} />
      <Roof geometry={geometry} />

      {/* Windows on main-building facades */}
      {(["front", "back", "left", "right"] as const)
        .filter((f) => {
          const fp = geometry.building.footprint.toLowerCase();
          // lshape: wing front, back section back + left + right
          // ushape: front only — other faces may be in the notch area
          if (fp === "lshape") return true; // all four sides handled per-volume below
          if (fp === "ushape") return f === "front";
          return true;
        })
        .map((f) => {
          const fp = geometry.building.footprint.toLowerCase();
          if (fp === "lshape") {
            const subVols = decomposeToRectVolumes(fp, geometry.building.widthM, geometry.building.depthM);
            const backSection = subVols[0]; // full-width back section (negative Z)
            const wing        = subVols[1]; // front-right wing (positive Z)

            if (f === "front") {
              // Wing's front face only — no windows in the empty left-front notch
              return (
                <FacadeWindowsMesh
                  key={f}
                  geometry={geometry}
                  facadeKey={f}
                  volumeOffsetX={wing.cx}
                  volumeOffsetZ={wing.cz}
                  volumeW={wing.width}
                  volumeD={wing.depth}
                />
              );
            }
            if (f === "back") {
              // Back section's rear face (full-width, faces away from camera)
              return (
                <FacadeWindowsMesh
                  key={f}
                  geometry={geometry}
                  facadeKey={f}
                  volumeOffsetX={backSection.cx}
                  volumeOffsetZ={backSection.cz}
                  volumeW={backSection.width}
                  volumeD={backSection.depth}
                />
              );
            }
            if (f === "left") {
              // Left face of the back section
              return (
                <FacadeWindowsMesh
                  key={f}
                  geometry={geometry}
                  facadeKey={f}
                  volumeOffsetX={backSection.cx}
                  volumeOffsetZ={backSection.cz}
                  volumeW={backSection.width}
                  volumeD={backSection.depth}
                />
              );
            }
            // Right face: full building depth, no override needed
          }
          return <FacadeWindowsMesh key={f} geometry={geometry} facadeKey={f} />;
        })}

      {/* L-shape inner front face: door + patio only — no supplemented windows here,
          they cause visual clutter near the 90° junction corner. */}

      {/* Door always on front face */}
      {geometry.door && <DoorMesh door={geometry.door} geometry={geometry} />}
      {geometry.patio && <PatioMesh patio={geometry.patio} geometry={geometry} />}

      {/* Secondary volumes */}
      {volumes.map((vol) => (
        <group key={vol.id}>
          <VolumeBody vol={vol} materials={geometry.materials} />
          <VolumeRoof vol={vol} materials={geometry.materials} />
          <VolumeWindows vol={vol} materials={geometry.materials} />
        </group>
      ))}
    </>
  );
}

// ─── Public component ─────────────────────────────────────────────────────────
interface House3DViewerProps {
  geometry: HouseGeometry3D;
  heightPx?: number;
}

export default function House3DViewer({ geometry, heightPx = 500 }: House3DViewerProps) {
  const { building } = geometry;
  const volumes = geometry.volumes ?? [];

  const maxExtentX = Math.max(
    building.widthM / 2,
    ...volumes.map((v) => Math.abs(v.offsetX) + v.widthM / 2),
  );
  const maxExtentZ = Math.max(
    building.depthM / 2,
    ...volumes.map((v) => Math.abs(v.offsetZ) + v.depthM / 2),
  );
  const maxDim = Math.max(maxExtentX, maxExtentZ) * 2;
  const camDist = maxDim * 1.8 + 8;
  const wallH = building.floors * building.floorHeightM;

  const camX = -camDist * 0.65;
  const camY = wallH * 1.2 + 5;
  const camZ = camDist * 0.85;

  return (
    <div
      style={{ height: heightPx }}
      className="w-full overflow-hidden rounded-xl border border-white/[0.07] bg-slate-950"
    >
      <Canvas
        shadows
        camera={{
          position: [camX, camY, camZ],
          fov: 40,
          near: 0.1,
          far: 1000,
        }}
        gl={{ antialias: true }}
      >
        <Suspense fallback={null}>
          <HouseScene geometry={geometry} />
          <OrbitControls
            enableDamping
            dampingFactor={0.06}
            minDistance={4}
            maxDistance={100}
            maxPolarAngle={Math.PI / 2 - 0.02}
            target={[0, wallH / 2, 0]}
          />
        </Suspense>
      </Canvas>
    </div>
  );
}
