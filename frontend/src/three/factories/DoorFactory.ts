// constructai/src/three/factories/DoorFactory.ts
//
// Ytterdörr med karm, panel, handtag och valfri skärmtak (canopy).

import * as THREE from "three";
import { MaterialLibrary } from "../MaterialLibrary";
import { LSHAPE_INNER_X, LSHAPE_INNER_Y } from "./_roofGeometry";
import type { HouseGeometry3D } from "../../shared/contracts/houseGeometry";

export interface DoorPlacementSpec {
  side: "front" | "back" | "left" | "right";
  hasCanopy: boolean;
  volumeIndex?: number;
}

export class DoorFactory {
  static build(spec: HouseGeometry3D, placement: DoorPlacementSpec): THREE.Group | null {
    if (!spec.door) return null;

    const group = new THREE.Group();
    group.name = "Door";

    const W = spec.building.widthM;
    const D = spec.building.depthM;
    const dW = spec.door.widthM;
    const dH = spec.door.heightM;
    const frameT = 0.07;
    const frameDepth = 0.12;

    const fp = spec.building.footprint.toLowerCase();
    let px: number, pz: number, rotY = 0;

    if (fp === "lshape") {
      // Dörren placeras på main bar's "south face" (inåtvända vägg mot
      // notch/wing), strax öster om dörrens vägg-segment. Härleds från
      // LSHAPE_INNER_* så proportioner förblir konsekventa.
      const innerX = (LSHAPE_INNER_X - 0.5) * W;
      const innerZ = -(LSHAPE_INNER_Y - 0.5) * D;
      pz = innerZ + 0.005;
      // xRel ∈ [0, 1] mappas till bar's south face x-range [-W/2, innerX]
      px = -W / 2 + spec.door.xRel * (innerX - (-W / 2));
      console.log('[door1] door placed', JSON.stringify({ side: 'step_front', x: +px.toFixed(2), z: +pz.toFixed(2), widthM: dW, heightM: dH, xRel: spec.door.xRel, innerX: +innerX.toFixed(2), innerZ: +innerZ.toFixed(2) }));
    } else {
      switch (placement.side) {
        case "front":
          px = (spec.door.xRel - 0.5) * W;
          pz = D / 2 + 0.005;
          break;
        case "back":
          px = (0.5 - spec.door.xRel) * W;
          pz = -(D / 2 + 0.005);
          rotY = Math.PI;
          break;
        case "left":
          px = -(W / 2 + 0.005);
          pz = (spec.door.xRel - 0.5) * D;
          rotY = -Math.PI / 2;
          break;
        case "right":
          px = W / 2 + 0.005;
          pz = (0.5 - spec.door.xRel) * D;
          rotY = Math.PI / 2;
          break;
      }
    }

    // Dörr får alltid en varm trä-brun, oberoende av trimColor. Variant
    // "wood_light" är opt-in via spec.door.material — annars default mörkt "wood".
    const doorMat = spec.door.material === "wood_light"
      ? MaterialLibrary.doorWoodLight("#c8a87a")
      : MaterialLibrary.doorWood("#5C3D1E");
    const frameMat = MaterialLibrary.windowFrameDark(spec.materials.trimColor);
    const handleMat = MaterialLibrary.doorDarkMetal();

    // Karm
    const top = new THREE.Mesh(
      new THREE.BoxGeometry(dW + frameT * 2, frameT, frameDepth),
      frameMat,
    );
    top.position.set(0, dH + frameT / 2, frameDepth / 2 - 0.04);
    top.castShadow = true;

    const leftJamb = new THREE.Mesh(
      new THREE.BoxGeometry(frameT, dH + frameT * 2, frameDepth),
      frameMat,
    );
    leftJamb.position.set(-(dW / 2 + frameT / 2), dH / 2, frameDepth / 2 - 0.04);
    leftJamb.castShadow = true;

    const rightJamb = new THREE.Mesh(
      new THREE.BoxGeometry(frameT, dH + frameT * 2, frameDepth),
      frameMat,
    );
    rightJamb.position.set(dW / 2 + frameT / 2, dH / 2, frameDepth / 2 - 0.04);
    rightJamb.castShadow = true;

    // Panel
    const panel = new THREE.Mesh(
      new THREE.BoxGeometry(dW - 0.02, dH - 0.02, 0.05),
      doorMat,
    );
    panel.position.set(0, dH / 2, 0.02);
    panel.castShadow = true;
    panel.receiveShadow = true;

    // Handtag — liten cylinder horisontellt
    const handle = new THREE.Mesh(
      new THREE.CylinderGeometry(0.02, 0.02, 0.12, 12),
      handleMat,
    );
    handle.rotation.z = Math.PI / 2;
    handle.position.set(dW / 2 - 0.12, dH / 2, 0.07);
    handle.castShadow = true;

    group.add(top, leftJamb, rightJamb, panel, handle);

    if (placement.hasCanopy) {
      const canopy = new THREE.Mesh(
        new THREE.BoxGeometry(dW + frameT * 4, 0.06, 0.9),
        MaterialLibrary.roofDarkMetal(),
      );
      canopy.position.set(0, dH + frameT + 0.15, 0.45);
      canopy.castShadow = true;
      canopy.receiveShadow = true;
      group.add(canopy);
    }

    group.position.set(px, 0, pz);
    group.rotation.y = rotY;
    return group;
  }
}
