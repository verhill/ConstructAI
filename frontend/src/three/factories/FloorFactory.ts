// constructai/src/three/factories/FloorFactory.ts
//
// Bygger bjälklag (golv) som syns genom fönsterhålen:
//   - Bottenplåt          (y = 0.02, precis ovanför fundamentet)
//   - Mellanbjälklag      (ett per våningsgräns, y = floorHeightM, 2*floorHeightM, ...)
//   - Vindsbjälklag       (y = wallH - thickness, precis under taket)
//
// Filosofi: deterministiskt + generaliserbart. Antalet bjälklag följer
// spec.building.floors. Använder befintliga trä-texturer (color + normal +
// roughness) från /textures/. Footprint-aware via buildFootprintShape.

import * as THREE from "three";
import type { HouseGeometry3D } from "../../shared/contracts/houseGeometry";
import { buildFootprintShape, decomposeToRectVolumes } from "./_roofGeometry";

// ── Konstanter ──────────────────────────────────────────────────────────────
// WALL_THICKNESS speglar VolumeFactory.ts — håll synkad om den ändras där.
const WALL_THICKNESS   = 1.2;
const SLAB_THICKNESS   = 0.18;
const GROUND_SLAB_LIFT = 0.02;
const ATTIC_TOP_GAP    = 0.04;
const TEXTURE_TILE_M   = 2.0;

let cachedFloorMaterial: THREE.MeshStandardMaterial | null = null;

export class FloorFactory {
  static build(spec: HouseGeometry3D): THREE.Group {
    const group = new THREE.Group();
    group.name = "Floors";

    const fp     = spec.building.footprint.toLowerCase();
    const W      = spec.building.widthM;
    const D      = spec.building.depthM;
    const floors = Math.max(1, spec.building.floors);
    const fH     = spec.building.floorHeightM;
    const wallH  = floors * fH;

    const mat = FloorFactory.getFloorMaterial();

    const ix = spec.building.lshapeInnerX;
    const iy = spec.building.lshapeInnerY;

    // ── Bottenplåt ──────────────────────────────────────────────────────────
    const ground = FloorFactory.buildSlab(fp, W, D, SLAB_THICKNESS, mat, ix, iy);
    ground.position.y = GROUND_SLAB_LIFT;
    ground.name = "Floor_Ground";
    group.add(ground);

    // ── Mellanbjälklag ──────────────────────────────────────────────────────
    for (let i = 1; i < floors; i++) {
      const slab = FloorFactory.buildSlab(fp, W, D, SLAB_THICKNESS, mat, ix, iy);
      slab.position.y = i * fH - SLAB_THICKNESS / 2;
      slab.name = `Floor_Mid_${i}`;
      group.add(slab);
    }

    // ── Vindsbjälklag ───────────────────────────────────────────────────────
    const attic = FloorFactory.buildSlab(fp, W, D, SLAB_THICKNESS, mat, ix, iy);
    attic.position.y = wallH - ATTIC_TOP_GAP - SLAB_THICKNESS / 2;
    attic.name = "Floor_Attic";
    group.add(attic);

    console.log(
      `[FloorFactory] built ${floors + 1} slabs ` +
      `(ground + ${floors - 1} mid + 1 attic), wallH=${wallH.toFixed(2)} fH=${fH.toFixed(2)}`
    );

    return group;
  }

  private static buildSlab(
    fp: string,
    W: number,
    D: number,
    thickness: number,
    mat: THREE.Material,
    innerX?: number,
    innerY?: number,
  ): THREE.Object3D {
    const T      = WALL_THICKNESS;
    const innerW = Math.max(0.1, W - T * 2);
    const innerD = Math.max(0.1, D - T * 2);

    if (fp === "rectangle" || fp === "square") {
      const geom = new THREE.BoxGeometry(innerW, thickness, innerD);
      FloorFactory.applyPlankUVs(geom, innerW, innerD);
      const mesh = new THREE.Mesh(geom, mat);
      mesh.castShadow = false;
      mesh.receiveShadow = true;
      return mesh;
    }

    // L-shape: two independent rectangles avoid the scaled-extrusion edge bleed.
    if (fp === "lshape") {
      const [mainBar, wing] = decomposeToRectVolumes(fp, W, D, innerX, innerY);
      const group = new THREE.Group();
      for (const vol of [mainBar, wing]) {
        const vW = Math.max(0.1, vol.width - T * 2);
        const vD = Math.max(0.1, vol.depth - T * 2);
        const geom = new THREE.BoxGeometry(vW, thickness, vD);
        FloorFactory.applyPlankUVs(geom, vW, vD);
        const mesh = new THREE.Mesh(geom, mat);
        mesh.position.set(vol.cx, 0, vol.cz);
        mesh.castShadow = false;
        mesh.receiveShadow = true;
        group.add(mesh);
      }
      return group;
    }

    const scaleW = innerW / W;
    const scaleD = innerD / D;
    const shape  = buildFootprintShape(fp, W, D);
    const geom   = new THREE.ExtrudeGeometry(shape, { depth: thickness, bevelEnabled: false });
    geom.rotateX(-Math.PI / 2);
    geom.scale(scaleW, 1, scaleD);
    FloorFactory.applyPlankUVs(geom, innerW, innerD);

    const mesh = new THREE.Mesh(geom, mat);
    mesh.castShadow = false;
    mesh.receiveShadow = true;
    return mesh;
  }

  private static applyPlankUVs(geom: THREE.BufferGeometry, W: number, D: number): void {
    const pos = geom.getAttribute("position") as THREE.BufferAttribute;
    const uvs = new Float32Array(pos.count * 2);
    for (let i = 0; i < pos.count; i++) {
      const x = pos.getX(i);
      const z = pos.getZ(i);
      uvs[i * 2 + 0] = (x + W / 2) / TEXTURE_TILE_M;
      uvs[i * 2 + 1] = (z + D / 2) / TEXTURE_TILE_M;
    }
    geom.setAttribute("uv", new THREE.BufferAttribute(uvs, 2));
  }

  private static getFloorMaterial(): THREE.MeshStandardMaterial {
    if (cachedFloorMaterial) return cachedFloorMaterial;

    const loader = new THREE.TextureLoader();

    const colorTex     = loader.load("/textures/door_wood_light_color.jpg");
    const normalTex    = loader.load("/textures/door_wood_light_normal.jpg");
    const roughnessTex = loader.load("/textures/door_wood_light_roughness.jpg");

    for (const tex of [colorTex, normalTex, roughnessTex]) {
      tex.wrapS = THREE.RepeatWrapping;
      tex.wrapT = THREE.RepeatWrapping;
      tex.anisotropy = 4;
    }
    colorTex.colorSpace = THREE.SRGBColorSpace;

    cachedFloorMaterial = new THREE.MeshStandardMaterial({
      map:          colorTex,
      normalMap:    normalTex,
      roughnessMap: roughnessTex,
      roughness:    1.0,
      metalness:    0.0,
      side:         THREE.DoubleSide,
    });

    return cachedFloorMaterial;
  }
}
