// constructai/src/three/factories/WindowFactory.ts
//
// Window assembly with real CSG holes in the wall geometry.
// buildCutters() returns BoxGeometry meshes positioned in world space —
// VolumeFactory subtracts these from the wall mesh before adding it to the scene.
// buildWindowAssembly() places glass, interior panel, casing, and mullions on
// the outer face of the wall; no depth-buffer tricks needed.
//
// ── Z convention (group-local, z=0 = wall outer face, z>0 = toward camera) ──
//   z = INTERIOR_Z  (0.002)  dark emissive panel
//   z = GLASS_Z     (0.010)  glass pane
//   z = 0 → +CASING_DEPTH   4 casing rails (outward, frame the opening)
//   z = MULLION_Z   (0.015)  mullions

import * as THREE from "three";
import { type WindowStyleKey } from "../MaterialLibrary";
import type { HouseGeometry3D, Window3D } from "../../shared/contracts/houseGeometry";
import { decomposeToRectVolumes } from "./_roofGeometry";

type Side = "front" | "back" | "left" | "right";

// ── Dimensions ────────────────────────────────────────────────────────────────

const GLASS_Z       = 0.001;
const MULLION_Z     = 0.006;
const CASING_DEPTH      = 0.07;
const CASING_Z          = CASING_DEPTH / 2;
const CASING_THICK      = 0.14;
const CASING_THICK_TOP  = 0.18;

// ── Helper types ──────────────────────────────────────────────────────────────
interface PlacedWindow {
  px: number; py: number; pz: number;
  rotY: number; spanW: number; winH: number;
}

// ── supplementFacades ─────────────────────────────────────────────────────────
function supplementFacades(
  facades: Record<string, Window3D[]>,
  floors: number,
  footprint: string,
): Record<string, Window3D[]> {
  const result: Record<string, Window3D[]> = {};
  for (const [k, v] of Object.entries(facades)) result[k] = [...v];

  const isComplex = ["lshape", "ushape"].includes(footprint.toLowerCase());
  const isLShape  = footprint.toLowerCase() === "lshape";

  for (const side of ["front", "back", "left", "right"] as const) {
    if (isComplex && side !== "front" &&
        !(isLShape && (side === "left" || side === "right" || side === "back"))) continue;

    // Supplement per-floor: only add defaults for floors with zero windows on this side.
    // Never overwrite Claude's real placement data for floors that already have windows.
    for (let floor = 0; floor < floors; floor++) {
      const existing    = result[side] ?? [];
      const hasThisFloor = existing.some(w => w.yFloor === floor);
      if (hasThisFloor) continue;

      const windows: Window3D[] = [];
      if (side === "front" && floor === 0) {
        windows.push({ xRel: 0.22, yFloor: 0, widthRel: 0.14, heightRel: 0.45 });
        windows.push({ xRel: 0.78, yFloor: 0, widthRel: 0.14, heightRel: 0.45 });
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
      console.log(`[pt4] supplement injected side=${side} floor=${floor} count=${windows.length} xRels=${windows.map(w => w.xRel.toFixed(2)).join(',')}`);
      result[side] = [...existing, ...windows];
    }
  }
  return result;
}

// ── supplementFacadesForVolume ────────────────────────────────────────────────
// Like supplementFacades but for one rectangular sub-volume of an L/U shape.
// Only fills missing floors for the specified exterior sides of that volume.
// Non-listed sides (junction/interior faces) are copied from spec.facades but
// never supplemented, so they stay empty when Claude didn't provide windows.
function supplementFacadesForVolume(
  exteriorSides: readonly Side[],
  facades: Record<string, Window3D[]>,
  floors: number,
): Record<Side, Window3D[]> {
  const result: Record<Side, Window3D[]> = {
    front: [...(facades.front ?? [])],
    back:  [...(facades.back  ?? [])],
    left:  [...(facades.left  ?? [])],
    right: [...(facades.right ?? [])],
  };
  for (const side of exteriorSides) {
    for (let floor = 0; floor < floors; floor++) {
      if (result[side].some(w => w.yFloor === floor)) continue;
      const count = side === "back" ? 3 : 2;
      for (let i = 0; i < count; i++) {
        result[side].push({
          xRel: (i + 1) / (count + 1),
          yFloor: floor,
          widthRel: 0.13,
          heightRel: 0.45,
        });
      }
      console.log(`[pt4] volume-supplement injected side=${side} floor=${floor} count=${count} xRels=defaults(1/${count + 1}..)`);
    }
  }
  return result;
}

// ── placeWindow ───────────────────────────────────────────────────────────────
function placeWindow(
  side: Side, win: Window3D,
  W: number, D: number, fH: number,
  offsetX = 0, offsetZ = 0, wallYBase = 0,
): PlacedWindow {
  const winH      = win.heightRel * fH;
  const floorBase = wallYBase + win.yFloor * fH;
  const py        = Math.max(winH / 2 + 0.05, floorBase + fH * 0.6);

  let px = offsetX, pz = offsetZ, rotY = 0, spanW = 0;
  switch (side) {
    case "front":
      px    = offsetX + (win.xRel - 0.5) * W;
      pz    = offsetZ + D / 2 + 0.001;
      spanW = win.widthRel * W;
      break;
    case "back":
      px    = offsetX + (0.5 - win.xRel) * W;
      pz    = offsetZ - D / 2 - 0.001;
      rotY  = Math.PI;
      spanW = win.widthRel * W;
      break;
    case "left":
      px    = offsetX - W / 2 - 0.001;
      pz    = offsetZ + (win.xRel - 0.5) * D;
      rotY  = -Math.PI / 2;
      spanW = win.widthRel * D;
      break;
    case "right":
      px    = offsetX + W / 2 + 0.001;
      pz    = offsetZ + (0.5 - win.xRel) * D;
      rotY  = Math.PI / 2;
      spanW = win.widthRel * D;
      break;
  }
  return { px, py, pz, rotY, spanW, winH };
}

// ── styleAdjustments ──────────────────────────────────────────────────────────
function styleAdjustments(
  style: WindowStyleKey, span: number, height: number,
): { span: number; height: number } {
  switch (style) {
    case "modern_large":      return { span: span * 1.05, height: height * 1.1 };
    case "narrow_horizontal": return { span: span * 1.15, height: height * 0.55 };
    default:                  return { span, height };
  }
}

// ── Material factories ────────────────────────────────────────────────────────

function createInteriorPanelMaterial(): THREE.MeshStandardMaterial {
  return new THREE.MeshStandardMaterial({
    color: 0x1a1008,
    emissive: new THREE.Color(0xe07010),
    emissiveIntensity: 0.5,
    roughness: 1.0,
    metalness: 0.0,
    side: THREE.DoubleSide,
    depthWrite: true,
    depthTest: true,
  });
}

function createWindowGlassMaterial(): THREE.MeshPhysicalMaterial {
  return new THREE.MeshPhysicalMaterial({
    color: 0xaaccdd,
    transparent: true,
    opacity: 0.18,
    roughness: 0.0,
    metalness: 0.0,
    reflectivity: 0.8,
    envMapIntensity: 1.5,
    depthWrite: false,
    side: THREE.DoubleSide,
  });
}

// ── Casing material (trä-textur, cachas på modul-nivå) ───────────────────────
let cachedCasingMaterial: THREE.MeshStandardMaterial | null = null;

function getCasingMaterial(): THREE.MeshStandardMaterial {
  if (cachedCasingMaterial) return cachedCasingMaterial;

  const loader = new THREE.TextureLoader();
  const colorTex     = loader.load("/textures/door_wood_light_color.jpg");
  const normalTex    = loader.load("/textures/door_wood_light_normal.jpg");
  const roughnessTex = loader.load("/textures/door_wood_light_roughness.jpg");

  for (const tex of [colorTex, normalTex, roughnessTex]) {
    tex.wrapS = THREE.RepeatWrapping;
    tex.wrapT = THREE.RepeatWrapping;
    tex.anisotropy = 4;
    tex.repeat.set(0.5, 0.5);
  }
  colorTex.colorSpace = THREE.SRGBColorSpace;

  cachedCasingMaterial = new THREE.MeshStandardMaterial({
    map:          colorTex,
    normalMap:    normalTex,
    roughnessMap: roughnessTex,
    roughness:    1.0,
    metalness:    0.0,
  });
  return cachedCasingMaterial;
}

// ── addMullions ───────────────────────────────────────────────────────────────
function addMullions(
  group: THREE.Group,
  width: number,
  height: number,
  z: number,
  frameMat: THREE.Material,
): void {
  const t = 0.020;
  const d = 0.020;

  const hBar = new THREE.Mesh(new THREE.BoxGeometry(width - 0.08, t, d), frameMat);
  hBar.position.set(0, 0, z);
  hBar.castShadow    = false;
  hBar.receiveShadow = false;
  group.add(hBar);

  if (width > 1.0) {
    const vBar = new THREE.Mesh(new THREE.BoxGeometry(t, height - 0.08, d), frameMat);
    vBar.position.set(0, 0, z);
    vBar.castShadow    = false;
    vBar.receiveShadow = false;
    group.add(vBar);
  }
}

// ── buildWindowAssembly ───────────────────────────────────────────────────────
/**
 * Places window components on the outer wall face.
 * The wall already has a real hole cut by VolumeFactory — no depth tricks needed.
 *
 * Reveal depth comes from CSG hole inner faces (DoubleSide wall material).
 * Assembly contains only glass and mullions — no casing geometry.
 *
 * z = GLASS_Z   (0.001)  glass pane, flush with wall outer face
 * z = MULLION_Z (0.006)  mullions, just in front of glass
 */
function buildWindowAssembly(
  spanW: number,
  winH: number,
  glassMat: THREE.Material,
  _interiorMat: THREE.Material,
): THREE.Group {
  const group = new THREE.Group();

  // ── 1. Glass pane (flush with outer wall face) ──────────────────────────
  const glass = new THREE.Mesh(
    new THREE.PlaneGeometry(spanW - 0.02, winH - 0.02),
    glassMat,
  );
  glass.position.set(0, 0, GLASS_Z);
  glass.renderOrder   = 2;
  glass.castShadow    = false;
  glass.receiveShadow = false;
  group.add(glass);

  // ── 3. Reveal planes (line the inside of the CSG hole) ─────────────────
  const revealMat = new THREE.MeshStandardMaterial({
    color: 0xd8d0c4,
    roughness: 0.9,
    metalness: 0.0,
    side: THREE.DoubleSide,
    depthWrite: true,
    depthTest: true,
  });
  const rd = 0.28;

  const leftRev = new THREE.Mesh(new THREE.PlaneGeometry(rd, winH), revealMat);
  leftRev.rotation.y = Math.PI / 2;
  leftRev.position.set(-(spanW / 2), 0, -(rd / 2));
  group.add(leftRev);

  const rightRev = new THREE.Mesh(new THREE.PlaneGeometry(rd, winH), revealMat);
  rightRev.rotation.y = -Math.PI / 2;
  rightRev.position.set(spanW / 2, 0, -(rd / 2));
  group.add(rightRev);

  const topRev = new THREE.Mesh(new THREE.PlaneGeometry(spanW, rd), revealMat);
  topRev.rotation.x = Math.PI / 2;
  topRev.position.set(0, winH / 2, -(rd / 2));
  group.add(topRev);

  const bottomRev = new THREE.Mesh(new THREE.PlaneGeometry(spanW, rd), revealMat);
  bottomRev.rotation.x = -Math.PI / 2;
  bottomRev.position.set(0, -(winH / 2), -(rd / 2));
  group.add(bottomRev);

  // ── 4. Casing rails (trä-foder med djup och bredare överfoder) ─────────
  const casingMat   = getCasingMaterial();
  const topRailW    = spanW + 2 * (CASING_THICK + 0.02);
  const bottomRailW = spanW + 2 * CASING_THICK;
  const railZ       = CASING_DEPTH / 2 + 0.005;

  const addRail = (geom: THREE.BoxGeometry, x: number, y: number) => {
    const m = new THREE.Mesh(geom, casingMat);
    m.position.set(x, y, railZ);
    m.renderOrder   = 0;
    m.castShadow    = true;
    m.receiveShadow = true;
    group.add(m);
  };

  addRail(new THREE.BoxGeometry(topRailW, CASING_THICK_TOP, CASING_DEPTH), 0, winH / 2 + CASING_THICK_TOP / 2);
  addRail(new THREE.BoxGeometry(CASING_THICK, winH, CASING_DEPTH), -(spanW / 2 + CASING_THICK / 2), 0);
  addRail(new THREE.BoxGeometry(CASING_THICK, winH, CASING_DEPTH), (spanW / 2 + CASING_THICK / 2), 0);

  // Underfoder — explicit hanterad eftersom bottom-reveal-planen annars
  // skymmer den. Skjut ner aningen och säkerställ renderOrder över reveal.
  {
    const bottomGeom = new THREE.BoxGeometry(bottomRailW, CASING_THICK, CASING_DEPTH);
    const bottomMesh = new THREE.Mesh(bottomGeom, casingMat);
    bottomMesh.position.set(0, -(winH / 2 + CASING_THICK / 2) - 0.02, railZ);
    bottomMesh.renderOrder   = 1;
    bottomMesh.castShadow    = true;
    bottomMesh.receiveShadow = true;
    group.add(bottomMesh);
  }

  return group;
}

// ── buildDoorAwareStepFrontFacades ────────────────────────────────────────────
// Places one window per floor on each side of the door on the exposed front strip.
// The strip spans xRel ∈ [0, 1] (= world x ∈ [-W/2, innerXWorld]).
// Left window is centered in the zone left of the door; right window in the zone
// right of the door. Zones narrower than minZoneW get no window.
function buildDoorAwareStepFrontFacades(
  expWidth: number,
  spec: HouseGeometry3D,
  floors: number,
): Record<Side, Window3D[]> {
  if (!spec.door) {
    return supplementFacadesForVolume(["front"], { front: [] }, floors);
  }
  const doorXRel      = spec.door.xRel;
  const doorHalfW     = spec.door.widthM / 2;
  const clearance     = 0.35;
  const minZoneW      = 0.9;
  const leftEdgeXRel  = doorXRel - (doorHalfW + clearance) / expWidth;
  const rightEdgeXRel = doorXRel + (doorHalfW + clearance) / expWidth;

  const front: Window3D[] = [];
  for (let floor = 0; floor < floors; floor++) {
    if (leftEdgeXRel * expWidth >= minZoneW) {
      front.push({ xRel: leftEdgeXRel / 2, yFloor: floor, widthRel: 0.13, heightRel: 0.45 });
    }
    if ((1 - rightEdgeXRel) * expWidth >= minZoneW) {
      front.push({ xRel: (rightEdgeXRel + 1) / 2, yFloor: floor, widthRel: 0.13, heightRel: 0.45 });
    }
  }
  return { front, back: [], left: [], right: [] };
}

// ── splitLShapeFacades ────────────────────────────────────────────────────────
// Fördelar spec.facades (extraherade ur konceptbilden över HELA husets
// bredd/djup) på L-formens delvolymer med omskalad xRel/widthRel:
//  - front: världs-x avgör wing-front vs step_front
//  - right: världs-z avgör wing-right vs mainBar-right (ingen duplicering)
// widthRel skalas om så fysisk fönsterbredd bevaras när fasaden byter spann.
function splitLShapeFacades(
  spec: HouseGeometry3D,
  mainBar: { cx: number; cz: number; width: number; depth: number },
  wing:    { cx: number; cz: number; width: number; depth: number },
): {
  mainFacades: Record<string, Window3D[]>;
  wingFacades: Record<string, Window3D[]>;
  stepFront: Window3D[];
} {
  const W = spec.building.widthM;
  const D = spec.building.depthM;
  const innerXWorld = wing.cx - wing.width / 2;
  const expWidth    = W / 2 + innerXWorld;
  const junctionZ   = mainBar.cz + mainBar.depth / 2;
  const clampX      = (x: number) => Math.min(0.95, Math.max(0.05, x));

  const wingFront: Window3D[] = [];
  const stepFront: Window3D[] = [];
  for (const w of spec.facades.front ?? []) {
    const worldX = (w.xRel - 0.5) * W;
    if (worldX >= innerXWorld) {
      wingFront.push({ ...w, xRel: clampX((worldX - innerXWorld) / wing.width), widthRel: Math.min(0.4, w.widthRel * W / wing.width) });
    } else if (expWidth >= 1.5) {
      stepFront.push({ ...w, xRel: clampX((worldX + W / 2) / expWidth), widthRel: Math.min(0.4, w.widthRel * W / expWidth) });
    }
  }

  const mainRight: Window3D[] = [];
  const wingRight: Window3D[] = [];
  for (const w of spec.facades.right ?? []) {
    const worldZ = (0.5 - w.xRel) * D;
    if (worldZ >= junctionZ) {
      wingRight.push({ ...w, xRel: clampX(0.5 - (worldZ - wing.cz) / wing.depth), widthRel: Math.min(0.4, w.widthRel * D / wing.depth) });
    } else {
      mainRight.push({ ...w, xRel: clampX(0.5 - (worldZ - mainBar.cz) / mainBar.depth), widthRel: Math.min(0.4, w.widthRel * D / mainBar.depth) });
    }
  }

  console.log(`[pt8] splitLShapeFacades: front ${spec.facades.front?.length ?? 0} → wing=${wingFront.length} step=${stepFront.length}; right ${spec.facades.right?.length ?? 0} → main=${mainRight.length} wing=${wingRight.length}`);
  return {
    mainFacades: { ...spec.facades, front: [], right: mainRight },
    wingFacades: { ...spec.facades, front: wingFront, right: wingRight, left: [] },
    stepFront,
  };
}

// Sidor som ska få default-fönster: hoppa över sidor där Claude gav data —
// där ska bildens fönster styra, inte generiska utfyllnader.
function lshapeSupplementSides(
  spec: HouseGeometry3D,
  volume: "main" | "wing",
): Side[] {
  const hasFront = (spec.facades.front?.length ?? 0) > 0;
  const hasLeft  = (spec.facades.left?.length  ?? 0) > 0;
  const hasRight = (spec.facades.right?.length ?? 0) > 0;
  if (volume === "main") {
    const sides: Side[] = ["back"];
    if (!hasLeft)  sides.push("left");
    if (!hasRight) sides.push("right");
    return sides;
  }
  // Wing-left är den inre stegväggen (wing_left) — Claude har aldrig data för
  // den, så den supplementeras alltid.
  const sides: Side[] = ["left"];
  if (!hasFront) sides.push("front");
  if (!hasRight) sides.push("right");
  return sides;
}

// ── WindowFactory (public API) ────────────────────────────────────────────────
export class WindowFactory {

  /**
   * Returns BoxGeometry cutter meshes positioned in world space, one per window.
   * Generated for rectangle/square/lshape footprints (slab walls with CSG support).
   * VolumeFactory subtracts these from the wall mesh using three-bvh-csg.
   *
   * @param cutDepth  How deep to cut into the wall (m). Typically 0.35–0.50.
   */
  static buildCutters(
    spec: HouseGeometry3D,
    style: WindowStyleKey,
    cutDepth: number,
    rectVolumes?: ReturnType<typeof decomposeToRectVolumes>,
  ): THREE.Mesh[] {
    const fp = spec.building.footprint.toLowerCase();
    const isRect   = fp === "rectangle" || fp === "square";
    const isLShape = fp === "lshape";
    if (!isRect && !isLShape) return [];

    const W = spec.building.widthM;
    const D = spec.building.depthM;
    const fH = spec.building.floorHeightM;
    const cutMat = new THREE.MeshBasicMaterial();
    const cutters: THREE.Mesh[] = [];

    const addVolumeCutters = (
      facades: Record<Side, Window3D[]>,
      sides: readonly Side[],
      vol: { cx: number; cz: number; width: number; depth: number },
      sideTagOverride?: Partial<Record<Side, string>>,
    ) => {
      for (const side of sides) {
        const wins = facades[side];
        if (!wins?.length) continue;
        for (const win of wins) {
          if (win.yFloor >= spec.building.floors) continue;
          const placed = placeWindow(side, win, vol.width, vol.depth, fH, vol.cx, vol.cz, 0);
          const adj    = styleAdjustments(style, placed.spanW, placed.winH);
          const cy = placed.py;
          let geom: THREE.BoxGeometry;
          let cx: number, cz: number;
          switch (side) {
            case "front":
              geom = new THREE.BoxGeometry(adj.span, adj.height, cutDepth);
              cx = placed.px; cz = vol.cz + vol.depth / 2 - cutDepth / 2;
              break;
            case "back":
              geom = new THREE.BoxGeometry(adj.span, adj.height, cutDepth);
              cx = placed.px; cz = vol.cz - vol.depth / 2 + cutDepth / 2;
              break;
            case "left":
              geom = new THREE.BoxGeometry(cutDepth, adj.height, adj.span);
              cx = vol.cx - vol.width / 2 + cutDepth / 2; cz = placed.pz;
              break;
            case "right":
              geom = new THREE.BoxGeometry(cutDepth, adj.height, adj.span);
              cx = vol.cx + vol.width / 2 - cutDepth / 2; cz = placed.pz;
              break;
            default: continue;
          }
          const cutter = new THREE.Mesh(geom, cutMat);
          cutter.position.set(cx, cy, cz);
          cutter.userData.side = sideTagOverride?.[side] ?? side;
          cutters.push(cutter);
        }
      }
    };

    // L-shape: each sub-volume is an independent rectangle.
    // Main bar: back, left, right are exterior (front is junction with wing).
    // Wing: front, right are exterior (back is junction with main bar; inner vertical step not supplemented).
    if (isLShape && rectVolumes && rectVolumes.length >= 2) {
      const [mainBar, wing] = rectVolumes;
      const mainSides = ["back", "left", "right"] as const;
      const wingSides = ["front", "right", "left"] as const;
      console.log('[pt1] facades.left:', spec.facades.left?.length,
                  'facades.right:', spec.facades.right?.length,
                  'facades.front:', spec.facades.front?.length,
                  'facades.back:', spec.facades.back?.length);
      const split = splitLShapeFacades(spec, mainBar, wing);
      addVolumeCutters(
        supplementFacadesForVolume(lshapeSupplementSides(spec, "main"), split.mainFacades, spec.building.floors),
        mainSides, mainBar,
      );
      addVolumeCutters(
        supplementFacadesForVolume(lshapeSupplementSides(spec, "wing"), split.wingFacades, spec.building.floors),
        wingSides, wing,
        { left: "wing_left" },
      );
      // Exposed front strip: portion of mainBar's front face not covered by the wing.
      // The wing starts at x=innerXWorld, so x ∈ [-W/2, innerXWorld] is visible exterior.
      const innerXWorld = wing.cx - wing.width / 2;
      const expWidth    = W / 2 + innerXWorld;
      if (expWidth >= 1.5) {
        const expCX    = (innerXWorld - W / 2) / 2;
        const expFront = { cx: expCX, cz: mainBar.cz, width: expWidth, depth: mainBar.depth };
        const stepFacades = split.stepFront.length > 0
          ? { front: split.stepFront, back: [], left: [], right: [] }
          : buildDoorAwareStepFrontFacades(expWidth, spec, spec.building.floors);
        addVolumeCutters(
          stepFacades,
          ["front"], expFront,
          { front: "step_front" },
        );
      } else {
        console.log('[pt7] exposed front too narrow, skipping');
      }
      return cutters;
    }

    const supplemented = supplementFacades(spec.facades, spec.building.floors, fp);
    for (const side of ["front", "back", "left", "right"] as const) {
      const wins = supplemented[side];
      if (!wins?.length) continue;
      for (const win of wins) {
        if (win.yFloor >= spec.building.floors) continue;
        const placed = placeWindow(side, win, W, D, fH, 0, 0, 0);
        const adj    = styleAdjustments(style, placed.spanW, placed.winH);

        let geom: THREE.BoxGeometry;
        let cx: number, cy: number, cz: number;
        cy = placed.py;

        switch (side) {
          case "front":
            geom = new THREE.BoxGeometry(adj.span, adj.height, cutDepth);
            cx = placed.px;
            cz = D / 2 - cutDepth / 2;
            break;
          case "back":
            geom = new THREE.BoxGeometry(adj.span, adj.height, cutDepth);
            cx = placed.px;
            cz = -D / 2 + cutDepth / 2;
            break;
          case "left":
            geom = new THREE.BoxGeometry(cutDepth, adj.height, adj.span);
            cx = -W / 2 + cutDepth / 2;
            cz = placed.pz;
            break;
          case "right":
            geom = new THREE.BoxGeometry(cutDepth, adj.height, adj.span);
            cx = W / 2 - cutDepth / 2;
            cz = placed.pz;
            break;
          default:
            continue;
        }

        const cutter = new THREE.Mesh(geom, cutMat);
        cutter.position.set(cx, cy, cz);
        cutter.userData.side = side;
        cutters.push(cutter);
      }
    }

    return cutters;
  }

  static build(
    spec: HouseGeometry3D,
    style: WindowStyleKey,
    _frameKey: "dark" | "white" = "dark",
    rectVolumes?: ReturnType<typeof decomposeToRectVolumes>,
  ): THREE.Group {
    const group = new THREE.Group();
    group.name = "Windows";

    const glassMat    = createWindowGlassMaterial();
    const interiorMat = createInteriorPanelMaterial();

    const W  = spec.building.widthM;
    const D  = spec.building.depthM;
    const fH = spec.building.floorHeightM;
    const fp = spec.building.footprint.toLowerCase();

    console.log('[pt0] spec.building:', JSON.stringify({ footprint: fp, W, D, fH, floors: spec.building.floors }));
    console.log('[pt0] spec.facades:', JSON.stringify(spec.facades));
    for (const [fSide, fWins] of Object.entries(spec.facades)) {
      const dropped = fWins.filter(w => w.yFloor >= spec.building.floors).length;
      const ys = fWins.map(w => w.yFloor);
      console.log(`[pt3] facade=${fSide} count=${fWins.length} yFloorMin=${ys.length ? Math.min(...ys) : '-'} yFloorMax=${ys.length ? Math.max(...ys) : '-'} droppedByFloorFilter=${dropped}`);
    }

    const useSubVols = fp === "lshape" && rectVolumes && rectVolumes.length === 2;

    const placeAndAdd = (
      side: Side, w: Window3D,
      originW: number, originD: number,
      oX: number, oZ: number,
    ) => {
      if (w.yFloor >= spec.building.floors) return;
      const placed   = placeWindow(side, w, originW, originD, fH, oX, oZ, 0);
      const adj      = styleAdjustments(style, placed.spanW, placed.winH);
      const winGroup = buildWindowAssembly(
        adj.span, adj.height, glassMat, interiorMat,
      );
      winGroup.position.set(placed.px, placed.py, placed.pz);
      winGroup.rotation.y = placed.rotY;
      group.add(winGroup);
    };

    // L-shape: each sub-volume is an independent rectangle.
    // Main bar: back, left, right are exterior (front is junction with wing).
    // Wing: front, right are exterior (back is junction with main bar; inner vertical step not supplemented).
    // Wing front uses an empty base so supplementation always generates wing-local defaults,
    // avoiding misplaced xRel values from Claude's main-front analysis.
    if (useSubVols) {
      const [mainBar, wing] = rectVolumes!;
      const mainSides = ["back", "left", "right"] as const;
      const wingSides = ["front", "right", "left"] as const;
      const split = splitLShapeFacades(spec, mainBar, wing);
      const mainFacades = supplementFacadesForVolume(lshapeSupplementSides(spec, "main"), split.mainFacades, spec.building.floors);
      const wingFacades = supplementFacadesForVolume(lshapeSupplementSides(spec, "wing"), split.wingFacades, spec.building.floors);
      console.log('[pt2] useSubVols=true',
                  'mainFacades.left:', mainFacades.left?.length,
                  'mainFacades.right:', mainFacades.right?.length,
                  'wingFacades.front:', wingFacades.front?.length,
                  'wingFacades.right:', wingFacades.right?.length);
      for (const side of mainSides) {
        for (const w of mainFacades[side] ?? []) {
          if (w.yFloor < spec.building.floors) {
            const p = placeWindow(side, w, mainBar.width, mainBar.depth, fH, mainBar.cx, mainBar.cz, 0);
            console.log(`[pt5] window side=${side} volume=mainBar yFloor=${w.yFloor} xRel=${w.xRel.toFixed(2)} pos: x=${p.px.toFixed(2)} y=${p.py.toFixed(2)} z=${p.pz.toFixed(2)} rotY=${(p.rotY * 180 / Math.PI).toFixed(1)}°`);
          }
          placeAndAdd(side, w, mainBar.width, mainBar.depth, mainBar.cx, mainBar.cz);
        }
      }
      for (const side of wingSides) {
        for (const w of wingFacades[side] ?? []) {
          if (w.yFloor < spec.building.floors) {
            const p = placeWindow(side, w, wing.width, wing.depth, fH, wing.cx, wing.cz, 0);
            console.log(`[pt5] window side=${side} volume=wing yFloor=${w.yFloor} xRel=${w.xRel.toFixed(2)} pos: x=${p.px.toFixed(2)} y=${p.py.toFixed(2)} z=${p.pz.toFixed(2)} rotY=${(p.rotY * 180 / Math.PI).toFixed(1)}°`);
          }
          placeAndAdd(side, w, wing.width, wing.depth, wing.cx, wing.cz);
        }
      }
      // Exposed front strip of main bar (left portion not covered by wing).
      const expInnerX = wing.cx - wing.width / 2;
      const expWidth  = W / 2 + expInnerX;
      if (expWidth >= 1.5) {
        const expCX           = (expInnerX - W / 2) / 2;
        const expFrontFacades = split.stepFront.length > 0
          ? { front: split.stepFront, back: [], left: [], right: [] }
          : buildDoorAwareStepFrontFacades(expWidth, spec, spec.building.floors);
        for (const w of expFrontFacades.front ?? []) {
          if (w.yFloor < spec.building.floors) {
            const p   = placeWindow("front", w, expWidth, mainBar.depth, fH, expCX, mainBar.cz, 0);
            const adj = styleAdjustments(style, p.spanW, p.winH);
            console.log(`[pt5] window side=front volume=mainBar_exposed yFloor=${w.yFloor} xRel=${w.xRel.toFixed(2)} pos: x=${p.px.toFixed(2)} y=${p.py.toFixed(2)} z=${p.pz.toFixed(2)} rotY=${(p.rotY * 180 / Math.PI).toFixed(1)}°`);
            console.log('[door2] step_front window', JSON.stringify({ windowX: +p.px.toFixed(2), windowY: +p.py.toFixed(2), windowWidthM: +adj.span.toFixed(2), windowHeightM: +p.winH.toFixed(2) }));
          }
          placeAndAdd("front", w, expWidth, mainBar.depth, expCX, mainBar.cz);
        }
      } else {
        console.log('[pt7] exposed front too narrow, skipping');
      }
    } else {
      const supplemented = supplementFacades(spec.facades, spec.building.floors, fp);
      for (const side of ["front", "back", "left", "right"] as const) {
        const wins = supplemented[side];
        if (!wins?.length) continue;
        if (fp === "ushape" && side !== "front") continue;
        for (const w of wins) {
          placeAndAdd(side, w, W, D, 0, 0);
        }
      }
    }

    for (const v of spec.volumes ?? []) {
      for (const side of ["front", "back", "left", "right"] as const) {
        const wins = v.facades?.[side];
        if (!wins?.length) continue;
        for (const w of wins) {
          placeAndAdd(side, w, v.widthM, v.depthM, v.offsetX, v.offsetZ);
        }
      }
    }

    return group;
  }
}
