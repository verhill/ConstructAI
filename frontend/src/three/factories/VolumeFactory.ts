// constructai/src/three/factories/VolumeFactory.ts
//
// Bygger husvolymer (väggar + tak) från HouseGeometry3D-spec.
// Återanvänder dekompositionen från decomposeToRectVolumes och de
// validerade roof-geometri-byggarna i _roofGeometry.ts.

import * as THREE from "three";
import { CSG } from "three-csg-ts";
import { MaterialLibrary } from "../MaterialLibrary";
import type { HouseGeometry3D, Roof3D } from "../../shared/contracts/houseGeometry";
import { resolveExteriorMaterial, resolveRoofMaterial } from "../SpecResolver";
import {
  buildFootprintShape,
  buildGabledRoofGeometry,
  buildHipRoofGeometry,
  buildShedRoofGeometry,
  buildLShapeRoofGeometry,
  decomposeToRectVolumes,
  LSHAPE_INNER_X,
  LSHAPE_INNER_Y,
} from "./_roofGeometry";

const FOUNDATION_SLAB_H = 0.3;
const WALL_THICKNESS     = 1.2;

function isLongitudinal(roof: Roof3D, W: number, D: number): boolean {
  if (roof.ridgeDirection === "longitudinal") return true;
  if (roof.ridgeDirection === "transverse") return false;
  return W >= D;
}

function pitchToRidgeHeight(pitchDeg: number, span: number, existingRidgeH?: number): number {
  // Om backend redan satt ridgeHeightM, behåll det — annars härled från pitch.
  if (existingRidgeH && existingRidgeH > 0.1) return existingRidgeH;
  const tanP = Math.tan(THREE.MathUtils.degToRad(pitchDeg));
  return Math.max(0.5, span / 2 * tanP);
}

export class VolumeFactory {
  static build(spec: HouseGeometry3D, wallCutters: THREE.Mesh[] = []): {
    group: THREE.Group;
    wallTopHeight: number;
    rectVolumes: ReturnType<typeof decomposeToRectVolumes>;
  } {
    const group = new THREE.Group();
    group.name = "Volumes";

    const W = spec.building.widthM;
    const D = spec.building.depthM;
    const wallH = spec.building.floors * spec.building.floorHeightM;
    const fp = spec.building.footprint.toLowerCase();

    // ── Foundation ──────────────────────────────────────────────────────────
    group.add(VolumeFactory.buildFoundation(spec));

    // ── Walls ───────────────────────────────────────────────────────────────
    const wallMat = resolveExteriorMaterial(spec);
    console.log(`[VolumeFactory] building hollow walls: W=${W.toFixed(2)} H=${wallH.toFixed(2)} D=${D.toFixed(2)} thickness=${WALL_THICKNESS}`);
    if (fp === "rectangle" || fp === "square") {
      const walls = VolumeFactory.buildHollowWalls(W, wallH, D, wallCutters, wallMat);
      for (const w of walls) group.add(w);
    } else if (fp === "lshape") {
      const walls = VolumeFactory.buildLShapeSlabWalls(W, wallH, D, wallCutters, wallMat, spec.building.lshapeInnerX, spec.building.lshapeInnerY);
      for (const w of walls) group.add(w);
    } else {
      group.add(VolumeFactory.buildExtrudedWalls(fp, W, D, wallH, wallMat));
    }

    // ── Floor bands ─────────────────────────────────────────────────────────
    // Avstängda — vi vill ha kontinuerlig fasad utan synlig våningsdelare.

    // ── Roof ────────────────────────────────────────────────────────────────
    const roofMat = resolveRoofMaterial(spec);
    group.add(...VolumeFactory.buildRoof(spec, wallH, roofMat));

    // ── Secondary volumes (wings, porches) ──────────────────────────────────
    const volumes = spec.volumes ?? [];
    for (const v of volumes) {
      const vH = v.floors * v.floorHeightM;
      const vGroup = new THREE.Group();
      vGroup.name = `Volume_${v.id}`;

      const vWalls = VolumeFactory.buildBoxWalls(v.widthM, vH, v.depthM, resolveExteriorMaterial(spec));
      vWalls.position.set(v.offsetX, 0, v.offsetZ);
      vGroup.add(vWalls);

      const vRoofGeom = VolumeFactory.buildRoofGeometryFor(v.roof, v.widthM, v.depthM, vH);
      if (vRoofGeom) {
        const vRoof = new THREE.Mesh(vRoofGeom, resolveRoofMaterial(spec));
        vRoof.position.set(v.offsetX, 0, v.offsetZ);
        vRoof.castShadow = true;
        vRoof.receiveShadow = true;
        vGroup.add(vRoof);
      }

      group.add(vGroup);
    }

    return {
      group,
      wallTopHeight: wallH,
      rectVolumes: decomposeToRectVolumes(fp, W, D),
    };
  }

  // ── Hollow walls: 4 separate slabs, CSG cuts applied per side ───────────────
  private static buildHollowWalls(
    W: number, wallH: number, D: number,
    wallCutters: THREE.Mesh[],
    mat: THREE.Material,
  ): THREE.Mesh[] {
    const { front: fC, back: bC, left: lC, right: rC } =
      VolumeFactory.partitionCutters(wallCutters);

    const makeWall = (
      geom: THREE.BoxGeometry,
      x: number, z: number,
      cuts: THREE.Mesh[],
    ): THREE.Mesh => {
      const mesh = new THREE.Mesh(geom, mat);
      mesh.position.set(x, wallH / 2, z);
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      return cuts.length > 0
        ? VolumeFactory.applyWindowCuts(mesh, cuts, mat)
        : mesh;
    };

    return [
      makeWall(new THREE.BoxGeometry(W, wallH, WALL_THICKNESS), 0,  D / 2 - WALL_THICKNESS / 2, fC),
      makeWall(new THREE.BoxGeometry(W, wallH, WALL_THICKNESS), 0, -D / 2 + WALL_THICKNESS / 2, bC),
      makeWall(new THREE.BoxGeometry(WALL_THICKNESS, wallH, D), -W / 2 + WALL_THICKNESS / 2, 0, lC),
      makeWall(new THREE.BoxGeometry(WALL_THICKNESS, wallH, D),  W / 2 - WALL_THICKNESS / 2, 0, rC),
    ];
  }

  // ── L-shape walls: 6 individual slabs so CSG window cuts work ──────────────
  private static buildLShapeSlabWalls(
    W: number, wallH: number, D: number,
    wallCutters: THREE.Mesh[],
    mat: THREE.Material,
    innerX?: number, innerY?: number,
  ): THREE.Mesh[] {
    const T = WALL_THICKNESS;
    const ix = innerX ?? LSHAPE_INNER_X;
    const iy = innerY ?? LSHAPE_INNER_Y;
    const mainDepth  = (1 - iy) * D;
    const wingDepth  = iy * D;
    const wingWidth  = (1 - ix) * W;
    const innerXWorld = (ix - 0.5) * W;
    const backCZ     = -(D / 2 - mainDepth / 2);
    const wingCX     = (innerXWorld + W / 2) / 2;
    const wingCZ     = D / 2 - wingDepth / 2;
    const stepZ      = backCZ + mainDepth / 2; // inner horizontal step Z

    const { front: fC, back: bC, left: lC, right: rC, wingLeft: wlC, stepFront: sfC } =
      VolumeFactory.partitionCutters(wallCutters);

    const makeWall = (
      geom: THREE.BoxGeometry,
      x: number, z: number,
      cuts: THREE.Mesh[],
    ): THREE.Mesh => {
      const mesh = new THREE.Mesh(geom, mat);
      mesh.position.set(x, wallH / 2, z);
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      return cuts.length > 0
        ? VolumeFactory.applyWindowCuts(mesh, cuts, mat)
        : mesh;
    };

    const innerHorizW = W / 2 + innerXWorld; // = ix * W
    return [
      makeWall(new THREE.BoxGeometry(W,            wallH, T),         0,                    -D / 2 + T / 2, bC),  // back
      makeWall(new THREE.BoxGeometry(T,            wallH, D),         W / 2 - T / 2,        0,              rC),  // right (full depth)
      makeWall(new THREE.BoxGeometry(wingWidth,    wallH, T),         wingCX,               D / 2 - T / 2,  fC),  // front (wing face)
      makeWall(new THREE.BoxGeometry(T,            wallH, mainDepth), -W / 2 + T / 2,       backCZ,         lC),  // left (back strip)
      makeWall(new THREE.BoxGeometry(T,            wallH, wingDepth), innerXWorld + T / 2,   wingCZ,         wlC), // inner vertical step (outer face at x=innerXWorld)
      makeWall(new THREE.BoxGeometry(innerHorizW,  wallH, T),         (innerXWorld - W/2)/2, stepZ - T / 2,  sfC), // exposed main-bar front (outer face at z=stepZ)
    ];
  }

  // Splits a flat cutter array by wall face.
  // Front/back cutters have large |z| (fixed by WindowFactory); left/right have large |x|.
  // "wing_left" is the L-shape inner vertical step wall (tagged separately to avoid
  // routing to the main bar's left back-strip wall).
  private static partitionCutters(cutters: THREE.Mesh[]): {
    front: THREE.Mesh[]; back: THREE.Mesh[]; left: THREE.Mesh[]; right: THREE.Mesh[];
    wingLeft: THREE.Mesh[]; stepFront: THREE.Mesh[];
  } {
    const front: THREE.Mesh[]     = [];
    const back: THREE.Mesh[]      = [];
    const left: THREE.Mesh[]      = [];
    const right: THREE.Mesh[]     = [];
    const wingLeft: THREE.Mesh[]  = [];
    const stepFront: THREE.Mesh[] = [];
    for (const c of cutters) {
      const side = c.userData.side as string | undefined;
      if (side === "front")      { front.push(c);     continue; }
      if (side === "back")       { back.push(c);      continue; }
      if (side === "left")       { left.push(c);      continue; }
      if (side === "right")      { right.push(c);     continue; }
      if (side === "wing_left")  { wingLeft.push(c);  continue; }
      if (side === "step_front") { stepFront.push(c); continue; }
      // fallback: classify by dominant axis
      const ax = Math.abs(c.position.x);
      const az = Math.abs(c.position.z);
      if (az >= ax) {
        (c.position.z >= 0 ? front : back).push(c);
      } else {
        (c.position.x < 0 ? left : right).push(c);
      }
    }
    return { front, back, left, right, wingLeft, stepFront };
  }

  // ── Foundation: slab + optional plinth ──────────────────────────────────────
  private static buildFoundation(spec: HouseGeometry3D): THREE.Group {
    const g = new THREE.Group();
    g.name = "Foundation";

    const W = spec.building.widthM * 1.03;
    const D = spec.building.depthM * 1.03;
    const bH = Math.max(0, spec.building.basementM);
    const fp = spec.building.footprint;
    const mat = MaterialLibrary.accentStoneGrey(spec.materials.foundationColor);

    const shape = buildFootprintShape(fp, W, D, spec.building.lshapeInnerX, spec.building.lshapeInnerY);
    const slabGeom = new THREE.ExtrudeGeometry(shape, {
      depth: FOUNDATION_SLAB_H, bevelEnabled: false,
    });
    slabGeom.rotateX(-Math.PI / 2);
    const slab = new THREE.Mesh(slabGeom, mat);
    slab.position.y = -FOUNDATION_SLAB_H;
    slab.castShadow = true;
    slab.receiveShadow = true;
    g.add(slab);

    if (bH > 0) {
      const plinthGeom = new THREE.ExtrudeGeometry(shape, {
        depth: bH, bevelEnabled: false,
      });
      plinthGeom.rotateX(-Math.PI / 2);
      const plinth = new THREE.Mesh(plinthGeom, mat.clone());
      plinth.castShadow = true;
      plinth.receiveShadow = true;
      g.add(plinth);
    }

    return g;
  }

  // ── Rectangular wall box (secondary volumes only) ────────────────────────────
  private static buildBoxWalls(
    W: number, H: number, D: number,
    mat: THREE.Material,
  ): THREE.Mesh {
    const geom = new THREE.BoxGeometry(W, H, D);
    const mesh = new THREE.Mesh(geom, mat);
    mesh.position.y = H / 2;
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    return mesh;
  }

  // ── Extruded walls for L/U footprints ───────────────────────────────────────
  private static buildExtrudedWalls(
    fp: string, W: number, D: number, H: number,
    mat: THREE.Material,
  ): THREE.Mesh {
    const shape = buildFootprintShape(fp, W, D);
    const geom = new THREE.ExtrudeGeometry(shape, { depth: H, bevelEnabled: false });
    geom.rotateX(-Math.PI / 2);
    const mesh = new THREE.Mesh(geom, mat);
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    return mesh;
  }

  // ── Roof dispatcher ─────────────────────────────────────────────────────────
  private static buildRoof(
    spec: HouseGeometry3D, wallH: number, mat: THREE.Material,
  ): THREE.Mesh[] {
    const fp = spec.building.footprint.toLowerCase();
    const W = spec.building.widthM;
    const D = spec.building.depthM;
    const roof = spec.roof;
    const oh = Math.max(0, roof.overhangM ?? 0);

    if (roof.type === "flat") {
      return [VolumeFactory.buildFlatRoof(spec, wallH, mat)];
    }

    if (fp === "lshape") {
      const tanP = Math.tan(THREE.MathUtils.degToRad(Math.max(roof.pitchDeg ?? 30, 5)));
      const geom = buildLShapeRoofGeometry(W, D, wallH, oh, tanP, spec.building.lshapeInnerX, spec.building.lshapeInnerY);
      const mesh = new THREE.Mesh(geom, mat);
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      return [mesh];
    }

    if (fp === "rectangle" || fp === "square") {
      const ridgeH = pitchToRidgeHeight(roof.pitchDeg ?? 35, isLongitudinal(roof, W, D) ? D : W, roof.ridgeHeightM);
      const geom = VolumeFactory.buildRoofGeometryFor(roof, W, D, wallH, ridgeH);
      if (!geom) return [];
      const mesh = new THREE.Mesh(geom, mat);
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      return [mesh];
    }

    // ushape eller annan komplex footprint: thin slab + pitched per sub-volym
    const meshes: THREE.Mesh[] = [];
    meshes.push(VolumeFactory.buildFootprintSlab(spec, wallH, mat));

    const subVols = decomposeToRectVolumes(fp, W, D);
    for (const sv of subVols) {
      const ridgeH = pitchToRidgeHeight(roof.pitchDeg ?? 35, isLongitudinal(roof, sv.width, sv.depth) ? sv.depth : sv.width, roof.ridgeHeightM);
      const geom = VolumeFactory.buildRoofGeometryFor(roof, sv.width, sv.depth, wallH, ridgeH, sv.cx, sv.cz);
      if (!geom) continue;
      const mesh = new THREE.Mesh(geom, mat);
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      meshes.push(mesh);
    }
    return meshes;
  }

  private static buildFlatRoof(
    spec: HouseGeometry3D, wallH: number, mat: THREE.Material,
  ): THREE.Mesh {
    const oh = Math.max(0, spec.roof.overhangM ?? 0);
    const fp = spec.building.footprint;
    const W = spec.building.widthM + oh * 2;
    const D = spec.building.depthM + oh * 2;

    if (fp === "rectangle" || fp === "square") {
      const geom = new THREE.BoxGeometry(W, 0.25, D);
      const mesh = new THREE.Mesh(geom, mat);
      mesh.position.y = wallH + 0.125;
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      return mesh;
    }

    const shape = buildFootprintShape(fp, W, D);
    const geom = new THREE.ExtrudeGeometry(shape, { depth: 0.25, bevelEnabled: false });
    geom.rotateX(-Math.PI / 2);
    const mesh = new THREE.Mesh(geom, mat);
    mesh.position.y = wallH;
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    return mesh;
  }

  private static buildFootprintSlab(
    spec: HouseGeometry3D, wallH: number, mat: THREE.Material,
  ): THREE.Mesh {
    const oh = Math.max(0, spec.roof.overhangM ?? 0);
    const W = spec.building.widthM + oh * 2;
    const D = spec.building.depthM + oh * 2;
    const thickness = 0.12;
    const shape = buildFootprintShape(spec.building.footprint, W, D);
    const geom = new THREE.ExtrudeGeometry(shape, { depth: thickness, bevelEnabled: false });
    geom.rotateX(-Math.PI / 2);
    const mesh = new THREE.Mesh(geom, mat);
    mesh.position.y = wallH;
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    return mesh;
  }

  // ── CSG: subtract window openings from a wall mesh ──────────────────────────
  // Each wall is cut independently; geometry result is in world space (mesh at origin).
  private static applyWindowCuts(
    wall: THREE.Mesh,
    cutters: THREE.Mesh[],
    mat: THREE.Material,
  ): THREE.Mesh {
    const wallBox = new THREE.Box3().setFromObject(wall);
    wallBox.expandByScalar(0.1);

    const filteredCutters = cutters.filter(cutter => {
      const cutBox = new THREE.Box3().setFromObject(cutter);
      return wallBox.intersectsBox(cutBox);
    });

    console.log(`[pt3] ${filteredCutters.length}/${cutters.length} cutters pass AABB for volume`);
    if (filteredCutters.length === 0) return wall;

    let current: THREE.Mesh = wall;
    for (const cutter of filteredCutters) {
      console.log(`[pt6] cutter side=${cutter.userData.side} local pos: x=${cutter.position.x.toFixed(2)} y=${cutter.position.y.toFixed(2)} z=${cutter.position.z.toFixed(2)}`);
      try {
        current.updateMatrix();
        cutter.updateMatrix();
        const wallCSG   = CSG.fromMesh(current);
        const cutCSG    = CSG.fromMesh(cutter);
        const resultCSG = wallCSG.subtract(cutCSG);
        const next      = CSG.toMesh(resultCSG, current.matrix, current.material as THREE.Material);
        console.log(`[pt4] CSG done, vertices: ${next.geometry.attributes.position.count}`);
        const revealMat = (wall.material as THREE.MeshStandardMaterial).clone();
        revealMat.side        = THREE.DoubleSide;
        revealMat.depthWrite  = true;
        revealMat.needsUpdate = true;
        next.material      = revealMat;
        next.castShadow    = true;
        next.receiveShadow = true;
        current = next;
      } catch (err) {
        console.error('[pt3] CSG FAILED:', err);
      }
    }
    return current;
  }

  private static buildRoofGeometryFor(
    roof: Roof3D, W: number, D: number, wallH: number,
    ridgeH?: number, cx = 0, cz = 0,
  ): THREE.BufferGeometry | null {
    const oh = Math.max(0, roof.overhangM ?? 0);
    const isLong = isLongitudinal(roof, W, D);
    const rH = ridgeH ?? pitchToRidgeHeight(roof.pitchDeg ?? 35, isLong ? D : W, roof.ridgeHeightM);

    switch (roof.type) {
      case "gabled":
        return buildGabledRoofGeometry(cx, cz, W, D, wallH, rH, oh, isLong);
      case "hip":
        return buildHipRoofGeometry(cx, cz, W, D, wallH, rH, oh, isLong);
      case "shed":
        return buildShedRoofGeometry(cx, cz, W, D, wallH, rH, oh);
      case "flat":
        return null;
      default:
        return buildGabledRoofGeometry(cx, cz, W, D, wallH, rH, oh, isLong);
    }
  }
}
