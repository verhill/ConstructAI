// constructai/src/three/factories/RoofDetailFactory.ts
//
// Detaljer på taket: stuprör/takrännor, skorsten, nockbeslag.
// Rännorna följer husets footprint längs takfoten.

import * as THREE from "three";
import { MaterialLibrary } from "../MaterialLibrary";
import { getFootprintPoints } from "./_roofGeometry";
import type { HouseGeometry3D } from "../../shared/contracts/houseGeometry";

export class RoofDetailFactory {
  static build(spec: HouseGeometry3D, opts: {
    hasGutters: boolean;
    hasChimney: boolean;
  }): THREE.Group {
    const group = new THREE.Group();
    group.name = "RoofDetails";

    const wallH = spec.building.floors * spec.building.floorHeightM;
    const oh = Math.max(0, spec.roof.overhangM ?? 0);
    const W = spec.building.widthM + oh * 2;
    const D = spec.building.depthM + oh * 2;
    const fp = spec.building.footprint;

    if (opts.hasGutters) {
      group.add(...RoofDetailFactory.buildGutters(fp, W, D, wallH));
    }

    if (opts.hasChimney && spec.roof.type !== "flat") {
      group.add(RoofDetailFactory.buildChimney(spec, wallH));
    }

    // Nockbeslag på pitched rektangulära tak — en tunn list längs åsen
    if ((fp === "rectangle" || fp === "square") && spec.roof.type === "gabled") {
      const cap = RoofDetailFactory.buildRidgeCap(spec, wallH);
      if (cap) group.add(cap);
    }

    return group;
  }

  // Cylindrisk takränna längs husets footprint-kant
  private static buildGutters(
    fp: string, W: number, D: number, wallH: number,
  ): THREE.Mesh[] {
    const mat = MaterialLibrary.windowFrameDark("#3a3c3f");
    const radius = 0.05;
    const meshes: THREE.Mesh[] = [];

    const points = getFootprintPoints(fp);
    // Konvertera till världskoordinater och bygg segment mellan varje par.
    // Z negeras eftersom väggar/tak roterar polygonen med rotateX(-π/2)
    // (ExtrudeGeometry → world.z = -shape.y); rännorna måste följa samma
    // konvention för att hamna ovanpå takfoten.
    for (let i = 0; i < points.length; i++) {
      const a = points[i];
      const b = points[(i + 1) % points.length];
      const ax = (a[0] - 0.5) * W;
      const az = (0.5 - a[1]) * D;
      const bx = (b[0] - 0.5) * W;
      const bz = (0.5 - b[1]) * D;
      const dx = bx - ax;
      const dz = bz - az;
      const len = Math.sqrt(dx * dx + dz * dz);
      if (len < 0.05) continue;

      const geom = new THREE.CylinderGeometry(radius, radius, len, 12, 1, false);
      const mesh = new THREE.Mesh(geom, mat);
      // Cylinder default är vertikal — rotera till horisontell längs XZ-segmentet
      mesh.rotation.z = Math.PI / 2;
      mesh.rotation.y = -Math.atan2(dz, dx);
      mesh.position.set((ax + bx) / 2, wallH - 0.03, (az + bz) / 2);
      mesh.castShadow = true;
      meshes.push(mesh);
    }
    return meshes;
  }

  private static buildChimney(spec: HouseGeometry3D, wallH: number): THREE.Mesh {
    const mat = MaterialLibrary.accentStoneGrey("#8a8580");
    // Skorstenen placeras något åt sidan av åsen
    const W = spec.building.widthM;
    const D = spec.building.depthM;
    const cw = 0.55, cd = 0.55, ch = 1.6;

    const pitch = THREE.MathUtils.degToRad(spec.roof.pitchDeg ?? 35);
    const isLong = spec.roof.ridgeDirection !== "transverse" && W >= D;
    const span = isLong ? D : W;
    // Placera 1.5m från åsen längs sluttningen
    const offset = 1.5;
    const localY = wallH + Math.tan(pitch) * (span / 2 - offset);
    const pos = isLong
      ? { x: W * 0.25, y: localY + ch / 2, z: -offset }
      : { x: -offset, y: localY + ch / 2, z: D * 0.25 };

    const geom = new THREE.BoxGeometry(cw, ch, cd);
    const mesh = new THREE.Mesh(geom, mat);
    mesh.position.set(pos.x, pos.y, pos.z);
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    return mesh;
  }

  private static buildRidgeCap(
    spec: HouseGeometry3D, wallH: number,
  ): THREE.Mesh | null {
    const W = spec.building.widthM;
    const D = spec.building.depthM;
    const oh = Math.max(0, spec.roof.overhangM ?? 0);
    const pitch = THREE.MathUtils.degToRad(spec.roof.pitchDeg ?? 35);
    const isLong = spec.roof.ridgeDirection !== "transverse" && W >= D;
    const span = isLong ? D : W;
    const ridgeH = spec.roof.ridgeHeightM > 0.1
      ? spec.roof.ridgeHeightM
      : (span / 2) * Math.tan(pitch);

    const length = isLong ? W + oh * 2 : D + oh * 2;
    const geom = new THREE.BoxGeometry(length, 0.08, 0.18);
    const mat = MaterialLibrary.roofDarkMetal();
    const mesh = new THREE.Mesh(geom, mat);
    mesh.position.y = wallH + ridgeH + 0.04;
    if (!isLong) mesh.rotation.y = Math.PI / 2;
    mesh.castShadow = true;
    return mesh;
  }
}
