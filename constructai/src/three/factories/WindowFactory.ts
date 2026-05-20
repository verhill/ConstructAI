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
import { MaterialLibrary, type WindowStyleKey } from "../MaterialLibrary";
import type { HouseGeometry3D, Window3D } from "../../domain/model3d/houseGeometry";
import { decomposeToRectVolumes } from "./_roofGeometry";

type Side = "front" | "back" | "left" | "right";

// ── Dimensions ────────────────────────────────────────────────────────────────
const WALL_OUTSET   = -0.4;
const GLASS_Z       = 0.001;
const MULLION_Z     = 0.006;
const CASING_DEPTH  = 0.08;
const CASING_Z      = CASING_DEPTH / 2;
const CASING_THICK  = 0.12;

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
  const result: Record<string, Window3D[]> = { ...facades };
  const isComplex = ["lshape", "ushape"].includes(footprint.toLowerCase());
  const isLShape  = footprint.toLowerCase() === "lshape";

  for (const side of ["front", "back", "left", "right"] as const) {
    if (isComplex && side !== "front" &&
        !(isLShape && (side === "left" || side === "right" || side === "back"))) continue;
    if (result[side]?.length) continue;

    if (side === "back" && result.front?.length) {
      result.back = result.front.map(w => ({ ...w, xRel: 1 - w.xRel }));
      continue;
    }

    const windows: Window3D[] = [];
    for (let floor = 0; floor < floors; floor++) {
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
    }
    result[side] = windows;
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
    side: THREE.FrontSide,
    depthWrite: true,
    depthTest: true,
  });
}

function createWindowGlassMaterial(): THREE.MeshPhysicalMaterial {
  return new THREE.MeshPhysicalMaterial({
    color: 0xaaccee,
    transparent: true,
    opacity: 0.15,
    roughness: 0.0,
    metalness: 0.0,
    reflectivity: 1.0,
    envMapIntensity: 3.0,
    depthWrite: false,
    side: THREE.FrontSide,
  });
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
  frameMat: THREE.Material,
  glassMat: THREE.Material,
  interiorMat: THREE.Material,
): THREE.Group {
  const group = new THREE.Group();

  // ── 1. Glass pane ───────────────────────────────────────────────────────
  const glass = new THREE.Mesh(
    new THREE.PlaneGeometry(spanW - 0.02, winH - 0.02),
    glassMat,
  );
  const glassZ = WALL_OUTSET + 0.010;
  glass.position.set(0, 0, glassZ);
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

  // ── 4. Casing rails ─────────────────────────────────────────────────────
  const railW = spanW + 2 * CASING_THICK;
  const addRail = (gx: THREE.BoxGeometry, x: number, y: number) => {
    const m = new THREE.Mesh(gx, frameMat);
    m.position.set(x, y, CASING_Z);
    m.renderOrder   = 0;
    m.castShadow    = false;
    m.receiveShadow = false;
    group.add(m);
  };
  addRail(new THREE.BoxGeometry(railW, CASING_THICK, CASING_DEPTH), 0,  winH / 2 + CASING_THICK / 2);
  addRail(new THREE.BoxGeometry(railW, CASING_THICK, CASING_DEPTH), 0, -(winH / 2 + CASING_THICK / 2));
  addRail(new THREE.BoxGeometry(CASING_THICK, winH, CASING_DEPTH), -(spanW / 2 + CASING_THICK / 2), 0);
  addRail(new THREE.BoxGeometry(CASING_THICK, winH, CASING_DEPTH),  (spanW / 2 + CASING_THICK / 2), 0);

  return group;
}

// ── WindowFactory (public API) ────────────────────────────────────────────────
export class WindowFactory {

  /**
   * Returns BoxGeometry cutter meshes positioned in world space, one per window.
   * Only generated for rectangle/square footprints (box walls).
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
    if (fp !== "rectangle" && fp !== "square") return [];

    const W = spec.building.widthM;
    const D = spec.building.depthM;
    const fH = spec.building.floorHeightM;
    const supplemented = supplementFacades(spec.facades, spec.building.floors, fp);
    const cutMat = new THREE.MeshBasicMaterial();
    const cutters: THREE.Mesh[] = [];

    for (const side of ["front", "back", "left", "right"] as const) {
      const wins = supplemented[side];
      if (!wins?.length) continue;

      for (const win of wins) {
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
    frameKey: "dark" | "white" = "dark",
    rectVolumes?: ReturnType<typeof decomposeToRectVolumes>,
  ): THREE.Group {
    const group = new THREE.Group();
    group.name = "Windows";

    const frameMat    = frameKey === "dark"
      ? MaterialLibrary.windowFrameDark(spec.materials.trimColor)
      : MaterialLibrary.windowFrameWhite();
    const glassMat    = createWindowGlassMaterial();
    const interiorMat = createInteriorPanelMaterial();

    const W  = spec.building.widthM;
    const D  = spec.building.depthM;
    const fH = spec.building.floorHeightM;
    const fp = spec.building.footprint.toLowerCase();

    const supplemented = supplementFacades(spec.facades, spec.building.floors, fp);
    const useSubVols   = fp === "lshape" && rectVolumes && rectVolumes.length === 2;

    const placeAndAdd = (
      side: Side, w: Window3D,
      originW: number, originD: number,
      oX: number, oZ: number,
    ) => {
      const placed   = placeWindow(side, w, originW, originD, fH, oX, oZ, 0);
      const adj      = styleAdjustments(style, placed.spanW, placed.winH);
      const winGroup = buildWindowAssembly(
        adj.span, adj.height, frameMat, glassMat, interiorMat,
      );
      winGroup.position.set(placed.px, placed.py, placed.pz);
      winGroup.rotation.y = placed.rotY;
      group.add(winGroup);
    };

    for (const side of ["front", "back", "left", "right"] as const) {
      const wins = supplemented[side];
      if (!wins?.length) continue;

      let originW = W, originD = D, oX = 0, oZ = 0;
      if (useSubVols) {
        const back = rectVolumes![0];
        const wing = rectVolumes![1];
        if (side === "front") {
          originW = wing.width; originD = wing.depth; oX = wing.cx; oZ = wing.cz;
        } else if (side === "back" || side === "left") {
          originW = back.width; originD = back.depth; oX = back.cx; oZ = back.cz;
        }
      } else if (fp === "ushape" && side !== "front") {
        continue;
      }

      for (const w of wins) {
        placeAndAdd(side, w, originW, originD, oX, oZ);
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
