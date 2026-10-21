// constructai/src/three/factories/_roofGeometry.ts
//
// Rena geometri-builders för tak. Inga material, ingen R3F.

import * as THREE from "three";

/**
 * Slope-projektion i meter-skala. UV.x = world.x, UV.y = slope-length
 * (avstånd från origin i YZ-planet). Detta gör att texturskarvar följer
 * takfallets faktiska längd från eave upp till nock, utan kompression
 * som ren XZ- eller XY-projektion skulle ge på branta sluttningar.
 * MaterialLibrary's `applyMaps(..., uvRepeat)` ger konsekvent tile-densitet
 * (tile-storlek = 1/uvRepeat meter).
 */
function addPlanarUVs(geom: THREE.BufferGeometry): void {
  const pos = geom.getAttribute("position") as THREE.BufferAttribute;
  const uvs = new Float32Array(pos.count * 2);
  for (let i = 0; i < pos.count; i++) {
    const y = pos.getY(i);
    const z = pos.getZ(i);
    const slopeLength = Math.sqrt(y * y + z * z);
    uvs[i * 2]     = pos.getX(i);
    uvs[i * 2 + 1] = slopeLength;
  }
  geom.setAttribute("uv", new THREE.BufferAttribute(uvs, 2));
}

/** Gabled tak (sadeltak) — en rektangulär volym. */
export function buildGabledRoofGeometry(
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
    verts = new Float32Array([
      cx - eW, wallH,  cz + eD,
      cx + eW, wallH,  cz + eD,
      cx + eW, ridge,  cz,
      cx - eW, ridge,  cz,
      cx + eW, wallH,  cz - eD,
      cx - eW, wallH,  cz - eD,
      cx - eW, ridge,  cz,
      cx + eW, ridge,  cz,
      cx - eW, wallH,  cz - eD,
      cx - eW, wallH,  cz + eD,
      cx - eW, ridge,  cz,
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
    verts = new Float32Array([
      cx,      ridge,  cz - eD,
      cx,      ridge,  cz + eD,
      cx - eW, wallH,  cz + eD,
      cx - eW, wallH,  cz - eD,
      cx,      ridge,  cz + eD,
      cx,      ridge,  cz - eD,
      cx + eW, wallH,  cz - eD,
      cx + eW, wallH,  cz + eD,
      cx - eW, wallH,  cz + eD,
      cx + eW, wallH,  cz + eD,
      cx,      ridge,  cz + eD,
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
  addPlanarUVs(g);
  return g;
}

/** Hip-tak. */
export function buildHipRoofGeometry(
  cx: number, cz: number,
  W: number, D: number,
  wallH: number,
  ridgeH: number,
  oh: number,
  isLongitudinal: boolean,
): THREE.BufferGeometry {
  const halfW = W / 2 + oh;
  const halfD = D / 2 + oh;
  const ridge = wallH + ridgeH;

  let verts: Float32Array;
  let idx: Uint16Array;

  if (isLongitudinal) {
    const ridgeLen = Math.max(W * 0.3, halfW - halfD);
    verts = new Float32Array([
      cx - halfW, wallH, cz + halfD,
      cx + halfW, wallH, cz + halfD,
      cx + ridgeLen, ridge, cz,
      cx - ridgeLen, ridge, cz,
      cx + halfW, wallH, cz - halfD,
      cx - halfW, wallH, cz - halfD,
      cx - ridgeLen, ridge, cz,
      cx + ridgeLen, ridge, cz,
      cx - halfW, wallH, cz + halfD,
      cx - halfW, wallH, cz - halfD,
      cx - ridgeLen, ridge, cz,
      cx + halfW, wallH, cz - halfD,
      cx + halfW, wallH, cz + halfD,
      cx + ridgeLen, ridge, cz,
    ]);
    idx = new Uint16Array([
      0, 1, 2,  0, 2, 3,
      4, 5, 6,  4, 6, 7,
      8, 9, 10,
      11, 12, 13,
    ]);
  } else {
    const ridgeLen = Math.max(D * 0.3, halfD - halfW);
    verts = new Float32Array([
      cx - halfW, wallH, cz + halfD,
      cx + halfW, wallH, cz + halfD,
      cx,         ridge, cz + ridgeLen,
      cx + halfW, wallH, cz - halfD,
      cx - halfW, wallH, cz - halfD,
      cx,         ridge, cz - ridgeLen,
      cx - halfW, wallH, cz - halfD,
      cx - halfW, wallH, cz + halfD,
      cx,         ridge, cz + ridgeLen,
      cx,         ridge, cz - ridgeLen,
      cx + halfW, wallH, cz + halfD,
      cx + halfW, wallH, cz - halfD,
      cx,         ridge, cz - ridgeLen,
      cx,         ridge, cz + ridgeLen,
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
  addPlanarUVs(g);
  return g;
}

/** Pulpettak. */
export function buildShedRoofGeometry(
  cx: number, cz: number,
  W: number, D: number,
  wallH: number,
  ridgeH: number,
  oh: number,
): THREE.BufferGeometry {
  const halfW = W / 2 + oh;
  const halfD = D / 2 + oh;
  const highH = wallH + ridgeH;
  const verts = new Float32Array([
    cx - halfW, wallH,  cz + halfD,
    cx + halfW, wallH,  cz + halfD,
    cx + halfW, highH,  cz - halfD,
    cx - halfW, highH,  cz - halfD,
  ]);
  const idx = new Uint16Array([0, 1, 2,  0, 2, 3]);
  const g = new THREE.BufferGeometry();
  g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  g.computeVertexNormals();
  addPlanarUVs(g);
  return g;
}

/**
 * L-shape gabled roof — DETERMINISTIC geometry (rev 2026-05-15).
 *
 * Två sammanhängande sadeltak som möts i en apex-punkt över byggnadens
 * inre rätvinkliga skarv. Innerhörnet ger en valley (ränndal); ytter-
 * hörnet ger en hip (grad). Alla ytor delar vertices längs valley/hip
 * så taket är ett slutet 2-manifold utan hål eller överlapp.
 *
 * VÄRLDS-konvention (matchar väggar+grund: buildFootprintShape extruderas
 * och rotateX(-π/2) negerar polygonens z-värden i världen, så den
 * effektiva väggkonventionen är main bar BAK + wing FRAM):
 *   Main bar (back strip):   x ∈ [-W/2, +W/2],  z ∈ [-D/2,    -0.075D]  (depth 0.425D)
 *   Wing (front-right):      x ∈ [   0, +W/2],  z ∈ [-0.075D, +D/2]      (depth 0.575D)
 *   Inner concave corner:    (0, -0.075D)
 *   Convex outer corner:     (+W/2, -0.075D)
 *
 * Designval: båda nockarna ligger på SAMMA höjd hU. Det valet ger den
 * arkitektoniskt rena geometrin i referensbilderna (en grad + en ränndal
 * båda i 45° plan-vinkel från apex). Som halv-span används min(mD, wW)/2,
 * så taket håller sig lågt och proportionerligt; vingens slope blir då
 * något flackare än spec-pitch i vinkelrätt-mot-nock riktning om wW > mD.
 */
export interface LShapeRoofParams {
  /** x-koordinat för inre concave-cornern (wing's west wall). */
  xInner: number;
  /** z-koordinat för inre concave-cornern (main bar's south wall). */
  zInner: number;
  /** main bar depth (Z-span). */
  mD: number;
  /** wing width (X-span). */
  wW: number;
  /** z-koordinat för main bar's nock (along X-axis). */
  midZmain: number;
  /** x-koordinat för wing's nock (along Z-axis). */
  midXwing: number;
  /** unified ridge height (apex y). */
  hU: number;
}

export function lshapeRoofParams(
  W: number, D: number, wallH: number, tanP: number,
  innerX?: number, innerY?: number,
): LShapeRoofParams {
  const ix = innerX ?? LSHAPE_INNER_X;
  const iy = innerY ?? LSHAPE_INNER_Y;
  const xInner = (ix - 0.5) * W;
  const zInner = -(iy - 0.5) * D;
  const mD = (1 - iy) * D;
  const wW = (1 - ix) * W;
  const midZmain = (-D / 2 + zInner) / 2;
  const midXwing = (xInner + W / 2) / 2;
  const halfSpan = Math.min(mD, wW) / 2;
  const hU = wallH + halfSpan * tanP;
  return { xInner, zInner, mD, wW, midZmain, midXwing, hU };
}

/** Apex-punkt där main bars och wings nockar möts (på main bars nocklinje). */
export function lshapeApex(p: LShapeRoofParams): readonly [number, number, number] {
  return [p.midXwing, p.hU, p.midZmain] as const;
}

/** Valley-linje (innerhörn): inre concave-cornern vid eave-nivå → apex. */
export function lshapeValleyEndpoints(
  p: LShapeRoofParams, wallH: number, oh: number,
): readonly [readonly [number, number, number], readonly [number, number, number]] {
  return [
    [p.xInner - oh, wallH, p.zInner + oh],
    lshapeApex(p),
  ] as const;
}

/** Hip-linje (ytterhörn): konvex outer-corner vid eave-nivå → apex. */
export function lshapeHipEndpoints(
  W: number, p: LShapeRoofParams, wallH: number, oh: number,
): readonly [readonly [number, number, number], readonly [number, number, number]] {
  return [
    [+W / 2 + oh, wallH, p.zInner + oh],
    lshapeApex(p),
  ] as const;
}

export function buildLShapeRoofGeometry(
  W: number, D: number,
  wallH: number, oh: number, tanP: number,
  innerX?: number, innerY?: number,
): THREE.BufferGeometry {
  const p = lshapeRoofParams(W, D, wallH, tanP, innerX, innerY);
  const { xInner, zInner, midZmain, midXwing, hU } = p;

  // ── 11 unika världspunkter ──────────────────────────────────────────────
  // Main bar BAK (z negativt), wing FRAM (z positivt).
  // Inre concave-cornern ligger vid (xInner, zInner); eaverna sträcker sig
  // utåt med `oh` från väggarna. På vingens västra sida betyder det att
  // eave-x är xInner - oh, INTE bara -oh.
  const V0:  [number, number, number] = [-W / 2 - oh,  wallH, -D / 2 - oh]; // main back-west eave
  const V1:  [number, number, number] = [+W / 2 + oh,  wallH, -D / 2 - oh]; // main back-east eave
  const V2:  [number, number, number] = [-W / 2 - oh,  hU,    midZmain];    // main W ridge
  const V3:  [number, number, number] = [+W / 2 + oh,  hU,    midZmain];    // main E ridge
  const V4:  [number, number, number] = [-W / 2 - oh,  wallH, zInner + oh]; // main south-west eave (mot wing/notch)
  const V5:  [number, number, number] = [xInner - oh,  wallH, zInner + oh]; // INNER eave corner (valley fot)
  const V6:  [number, number, number] = [+W / 2 + oh,  wallH, zInner + oh]; // convex outer eave (hip fot)
  const V7:  [number, number, number] = [midXwing,     hU,    midZmain];    // APEX
  const V8:  [number, number, number] = [+W / 2 + oh,  wallH, +D / 2 + oh]; // wing front-east eave
  const V9:  [number, number, number] = [xInner - oh,  wallH, +D / 2 + oh]; // wing front-west eave
  const V10: [number, number, number] = [midXwing,     hU,    +D / 2 + oh]; // wing front ridge end

  // ── 8 plana ytor, flat-shaded via vertex-duplicering ────────────────────
  // Winding är CCW sett från utsidan så computeVertexNormals ger outward-normaler.
  const faces: ReadonlyArray<ReadonlyArray<readonly [number, number, number]>> = [
    // F1 main back slope (outward -Z) — V7 inkluderas som ridge-vertex så
    // manifold-edges matchar F2/F3:s split av nocken (V2-V7-V3); V7 är
    // kollinjärt med V2 och V3 så geometrin är oförändrad.
    [V0, V2, V7, V3, V1],
    [V4, V5, V7, V2],         // F2 main "south" slope, väster om apex (valley = V5→V7)
    [V3, V7, V6],             // F3 main "south" slope, öster om apex (hip = V7→V6)
    [V6, V7, V10, V8],        // F4 wing east slope (hip = V6→V7, delas med F3)
    [V9, V10, V7, V5],        // F5 wing west slope (valley = V7→V5, delas med F2)
    [V4, V2, V0],             // F6 main west gable
    [V1, V3, V6],             // F7 main east gable
    [V10, V9, V8],            // F8 wing front gable
  ];

  const positions: number[] = [];
  const indices: number[] = [];
  for (const face of faces) {
    const base = positions.length / 3;
    for (const v of face) positions.push(v[0], v[1], v[2]);
    // Fan-triangulering från första vertexet (alla ytor är konvexa).
    for (let i = 1; i < face.length - 1; i++) {
      indices.push(base, base + i, base + i + 1);
    }
  }

  const g = new THREE.BufferGeometry();
  g.setAttribute("position", new THREE.BufferAttribute(new Float32Array(positions), 3));
  g.setIndex(new THREE.BufferAttribute(new Uint16Array(indices), 1));
  g.computeVertexNormals();
  addPlanarUVs(g);
  return g;
}

// ── Footprint-helpers ────────────────────────────────────────────────────────
export type Point2D = [number, number];

/**
 * L-shape inner concave corner i normaliserade polygon-koord [0,1]².
 * Single source of truth — getFootprintPoints, decomposeToRectVolumes och
 * lshapeRoofParams härleds från dessa två tal. Valt för att matcha
 * referensbilden `Lshape_mes2e1.png` (Cloudinary) som skickas till
 * konceptbild-genereringen så 3D-modellen får samma proportioner.
 *
 *   INNER_X = 0.45  → wing-bredd = (1 - 0.45)·W = 0.55·W
 *   INNER_Y = 0.55  → main bar-djup = (1 - 0.55)·D = 0.45·D   (after rotateX)
 */
export const LSHAPE_INNER_X = 0.45;
export const LSHAPE_INNER_Y = 0.55;

export function getFootprintPoints(shapeKey: string, innerX?: number, innerY?: number): Point2D[] {
  switch (shapeKey.toLowerCase()) {
    case "lshape": {
      const ix = innerX ?? LSHAPE_INNER_X;
      const iy = innerY ?? LSHAPE_INNER_Y;
      return [
        [0, iy], [ix, iy], [ix, 0],
        [1, 0], [1, 1], [0, 1],
      ];
    }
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

export interface RectVolume {
  cx: number; cz: number; width: number; depth: number;
}

export function decomposeToRectVolumes(
  shapeKey: string, W: number, D: number,
  innerX?: number, innerY?: number,
): RectVolume[] {
  switch (shapeKey.toLowerCase()) {
    case "lshape": {
      const ix = innerX ?? LSHAPE_INNER_X;
      const iy = innerY ?? LSHAPE_INNER_Y;
      const mainDepth = (1 - iy) * D;
      const wingDepth = iy * D;
      const wingWidth = (1 - ix) * W;
      const innerXWorld = (ix - 0.5) * W;
      return [
        { cx: 0,                             cz: -(D / 2 - mainDepth / 2), width: W,         depth: mainDepth },
        { cx: (innerXWorld + W / 2) / 2,     cz:  (D / 2 - wingDepth / 2), width: wingWidth, depth: wingDepth },
      ];
    }
    case "ushape": {
      const botDepth = 0.4 * D;
      const wingDepth = 0.6 * D;
      const wingWidth = W / 3;
      const wingCZ = -D / 2 + botDepth + wingDepth / 2;
      return [
        { cx: 0,      cz: -D / 2 + botDepth / 2, width: W,         depth: botDepth },
        { cx: -W / 3, cz: wingCZ,                width: wingWidth, depth: wingDepth },
        { cx:  W / 3, cz: wingCZ,                width: wingWidth, depth: wingDepth },
      ];
    }
    default:
      return [{ cx: 0, cz: 0, width: W, depth: D }];
  }
}

export function buildFootprintShape(
  shapeKey: string, W: number, D: number,
  innerX?: number, innerY?: number,
): THREE.Shape {
  const pts = getFootprintPoints(shapeKey, innerX, innerY);
  const s = new THREE.Shape();
  pts.forEach(([x, z], i) => {
    const px = (x - 0.5) * W;
    const pz = (z - 0.5) * D;
    if (i === 0) s.moveTo(px, pz);
    else s.lineTo(px, pz);
  });
  s.closePath();
  return s;
}
