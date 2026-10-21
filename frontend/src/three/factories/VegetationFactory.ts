// constructai/src/three/factories/VegetationFactory.ts
//
// Instanced björkar. Variation per instans för att undvika "lollipop"-känsla:
//   - Höjd-skala ±20% (seeded random från instans-index)
//   - Krona som IcosahedronGeometry subdiv 1 med oregelbunden per-axel scale
//   - Per-instance färgvariation på lövverket (grön-ton ±15%)
//   - Trunk-skala lätt random för naturlig look
// Behåller InstancedMesh-strukturen för prestanda.

import * as THREE from "three";
import { MaterialLibrary } from "../MaterialLibrary";

const TRUNK_RADIUS = 0.12;
const TRUNK_HEIGHT = 4.0;
const FOLIAGE_RADIUS = 1.5;

// Hash-baserad pseudo-random: deterministisk men osmält distribution.
function hash01(seed: number): number {
  const x = Math.sin(seed * 12.9898 + 78.233) * 43758.5453;
  return x - Math.floor(x);
}

export class VegetationFactory {
  static buildBirches(
    count: number, buildingW: number, buildingD: number,
  ): THREE.Group {
    const group = new THREE.Group();
    group.name = "Vegetation";

    const clamped = Math.max(0, Math.min(count, 24));
    if (clamped === 0) return group;

    const trunkGeom = new THREE.CylinderGeometry(
      TRUNK_RADIUS * 0.8, TRUNK_RADIUS, TRUNK_HEIGHT, 8, 1, false,
    );
    // Icosahedron subdiv 1 → låg poly-count men inte perfekt sfär = mer organisk
    const foliageGeom = new THREE.IcosahedronGeometry(FOLIAGE_RADIUS, 1);

    const trunkMat = MaterialLibrary.birchBark();
    const foliageMat = MaterialLibrary.foliage();

    const trunks = new THREE.InstancedMesh(trunkGeom, trunkMat, clamped);
    const foliage = new THREE.InstancedMesh(foliageGeom, foliageMat, clamped);
    trunks.castShadow = true;
    foliage.castShadow = true;
    trunks.receiveShadow = true;
    foliage.receiveShadow = true;

    // Per-instance color buffer för lövverket
    foliage.instanceColor = new THREE.InstancedBufferAttribute(
      new Float32Array(clamped * 3), 3,
    );

    const m = new THREE.Matrix4();
    const q = new THREE.Quaternion();
    const tmpScale = new THREE.Vector3();
    const tmpPos = new THREE.Vector3();
    const tmpColor = new THREE.Color();
    const baseFoliage = new THREE.Color(0x4a7236);

    const exclusionRadius = Math.max(buildingW, buildingD) * 0.6 + 2;
    const placementRadius = exclusionRadius + 6;
    const seedBase = clamped * 17 + 23;

    for (let i = 0; i < clamped; i++) {
      // Position runt huset, jitter per index
      const angle = (i / clamped) * Math.PI * 2 + hash01(i + seedBase) * 0.6;
      const r = placementRadius + hash01(i * 3 + seedBase) * 8;
      const x = Math.cos(angle) * r;
      const z = Math.sin(angle) * r;

      // Höjd-skala ±20%
      const heightScale = 0.85 + hash01(i * 7 + 11) * 0.35;
      const trunkH = TRUNK_HEIGHT * heightScale;
      // Random Y-rotation
      const rotY = hash01(i * 5 + 31) * Math.PI * 2;
      q.setFromAxisAngle(new THREE.Vector3(0, 1, 0), rotY);

      // Trunk: lätt random horisontell scale, vertikal = heightScale
      const trunkXZ = 0.9 + hash01(i * 13 + 41) * 0.25;
      tmpScale.set(trunkXZ, heightScale, trunkXZ);
      tmpPos.set(x, trunkH / 2 - 0.3, z);
      m.compose(tmpPos, q, tmpScale);
      trunks.setMatrixAt(i, m);

      // Lövverk: per-axel oregelbunden scale så det inte ser ut som perfekt boll
      const fScaleX = (0.85 + hash01(i * 17 + 53) * 0.3) * heightScale;
      const fScaleY = (0.95 + hash01(i * 19 + 59) * 0.4) * heightScale;
      const fScaleZ = (0.85 + hash01(i * 23 + 61) * 0.3) * heightScale;
      tmpScale.set(fScaleX, fScaleY, fScaleZ);
      tmpPos.set(x, trunkH - 0.3, z);
      m.compose(tmpPos, q, tmpScale);
      foliage.setMatrixAt(i, m);

      // Per-instance color: variera lövverket ±15% i HSL-space
      const hueShift = (hash01(i * 29 + 67) - 0.5) * 0.04;     // ±0.02 hue
      const lightShift = (hash01(i * 31 + 71) - 0.5) * 0.18;   // ±0.09 lightness
      const satShift = (hash01(i * 37 + 73) - 0.5) * 0.15;     // ±0.075 sat
      tmpColor.copy(baseFoliage);
      const hsl = { h: 0, s: 0, l: 0 };
      tmpColor.getHSL(hsl);
      tmpColor.setHSL(
        (hsl.h + hueShift + 1) % 1,
        Math.max(0.2, Math.min(0.95, hsl.s + satShift)),
        Math.max(0.15, Math.min(0.55, hsl.l + lightShift)),
      );
      foliage.setColorAt(i, tmpColor);
    }

    trunks.instanceMatrix.needsUpdate = true;
    foliage.instanceMatrix.needsUpdate = true;
    if (foliage.instanceColor) foliage.instanceColor.needsUpdate = true;

    group.add(trunks, foliage);
    return group;
  }
}
