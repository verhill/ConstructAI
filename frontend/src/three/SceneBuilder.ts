// constructai/src/three/SceneBuilder.ts
//
// Orkestrator. build(spec) returnerar en THREE.Group som kan monteras i R3F
// via <primitive object={group}/>. applyEnvironment(scene, renderer) konfigurerar
// belysning + tonemapping + scene.environment (måste anropas separat eftersom
// dessa hör till scen/renderer, inte gruppen).
//
// Filosofin: ingen LLM-genererad renderkod körs nånsin. Allt visuellt resultat
// härleds deterministiskt från spec → samma input ger pixel-identiskt output.

import * as THREE from "three";
import type { HouseGeometry3D } from "../shared/contracts/houseGeometry";
import { LightingRig } from "./LightingRig";
import { EnvironmentFactory } from "./EnvironmentFactory";
import { VolumeFactory } from "./factories/VolumeFactory";
import { WindowFactory } from "./factories/WindowFactory";
import { DoorFactory } from "./factories/DoorFactory";
import { RoofDetailFactory } from "./factories/RoofDetailFactory";
import { FloorFactory } from "./factories/FloorFactory";
import { resolveWindowStyle, resolveExteriorKey, resolveRoofKey } from "./SpecResolver";
import { decomposeToRectVolumes } from "./factories/_roofGeometry";

export interface BuildResult {
  /** Root-gruppen för huset + omgivning. Monteras via <primitive object={...} />. */
  group: THREE.Group;
  /** Världs-bounding box för byggnaden (utan vegetation/mark). */
  buildingBBox: THREE.Box3;
  /** Vägghöjd i meter — bekvämlighet för camera-target. */
  wallHeight: number;
}

export class SceneBuilder {
  build(spec: HouseGeometry3D): BuildResult {
    SceneBuilder.validateOrWarn(spec);

    // ── DIAG: resolved material-keys (visar om SpecResolver default:ar rätt) ─
    console.log("[diag] spec.exteriorMaterial =", spec.exteriorMaterial,
                "→ resolved =", resolveExteriorKey(spec));
    console.log("[diag] spec.roofMaterial     =", spec.roofMaterial,
                "→ resolved =", resolveRoofKey(spec));

    const root = new THREE.Group();
    root.name = "HouseScene";

    // ── Pre-compute shared values ───────────────────────────────────────────
    const winStyle    = resolveWindowStyle(spec);
    const fp          = spec.building.footprint.toLowerCase();
    const ix          = spec.building.lshapeInnerX;
    const iy          = spec.building.lshapeInnerY;
    const rectVolumes = decomposeToRectVolumes(fp, spec.building.widthM, spec.building.depthM, ix, iy);

    // ── Window cutters for CSG (rectangle/square walls only) ────────────────
    const wallCutters = WindowFactory.buildCutters(spec, winStyle, 2.0, rectVolumes);
    if (wallCutters.length > 0) {
      const c = wallCutters[0];
      console.log(`[win-debug] cutter[0] world pos: x=${c.position.x.toFixed(3)} y=${c.position.y.toFixed(3)} z=${c.position.z.toFixed(3)}`);
    } else {
      console.warn("[win-debug] buildCutters returned 0 cutters — footprint may not be rectangle/square");
    }

    // ── Volymer (väggar, fundament, tak, sub-volymer) ───────────────────────
    const volResult = VolumeFactory.build(spec, wallCutters);
    root.add(volResult.group);

    // ── Bjälklag (bottenplåt, mellan, vind) ─────────────────────────────────
    const floors = FloorFactory.build(spec);
    root.add(floors);

    // ── DIAG: kontrollera UV-attribut på alla meshes (taket har inga) ───────
    volResult.group.traverse((obj) => {
      const m = obj as THREE.Mesh;
      if (m.isMesh && m.geometry) {
        const hasUV = !!m.geometry.getAttribute("uv");
        const mat = m.material as THREE.MeshStandardMaterial;
        const hasMap = !!mat?.map;
        console.log(`[diag] mesh "${m.name || obj.parent?.name}" geom-uv=${hasUV} mat.map=${hasMap}`);
      }
    });

    // ── Fönster ─────────────────────────────────────────────────────────────
    const windows = WindowFactory.build(spec, winStyle, "dark", rectVolumes);
    root.add(windows);
    if (windows.children.length > 0) {
      const firstWin = windows.children[0] as THREE.Object3D;
      const wp = new THREE.Vector3();
      firstWin.getWorldPosition(wp);
      console.log(`[win-debug] window[0] world pos: x=${wp.x.toFixed(3)} y=${wp.y.toFixed(3)} z=${wp.z.toFixed(3)}`);
      console.log(`[win-debug] window[0] local pos: x=${firstWin.position.x.toFixed(3)} y=${firstWin.position.y.toFixed(3)} z=${firstWin.position.z.toFixed(3)}`);
      console.log(`[win-debug] window[0] rotY: ${(firstWin.rotation.y * 180 / Math.PI).toFixed(1)}°`);
      console.log(`[win-debug] building: W=${spec.building.widthM} D=${spec.building.depthM} fp=${fp}`);
    } else {
      console.warn("[win-debug] WindowFactory.build() produced 0 window groups");
    }

    // ── Dörr ────────────────────────────────────────────────────────────────
    const entranceSide = spec.entrance?.side ?? "front";
    const door = DoorFactory.build(spec, {
      side: entranceSide,
      hasCanopy: spec.entrance?.hasCanopy ?? false,
      volumeIndex: spec.entrance?.volumeIndex,
    });
    if (door) root.add(door);

    // ── Takdetaljer (rännor, skorsten, nockbeslag) ──────────────────────────
    const details = RoofDetailFactory.build(spec, {
      hasGutters: spec.hasGutters ?? true,
      hasChimney: spec.hasChimney ?? false,
    });
    root.add(details);

    // ── Omgivning ───────────────────────────────────────────────────────────
    // Träd avstängda tills vidare — VegetationFactory behålls intakt för
    // framtida bruk men anropas inte härifrån.
    const env = EnvironmentFactory.build(spec, {
      groundType: spec.environment?.groundType ?? "grass",
      hasTrees: false,
      treeCount: spec.environment?.treeCount ?? 8,
      entranceSide,
    });
    root.add(env);

    // ── BBox för shadow-frustum + kamera-target ─────────────────────────────
    const buildingBBox = new THREE.Box3().setFromObject(volResult.group);

    return {
      group: root,
      buildingBBox,
      wallHeight: volResult.wallTopHeight,
    };
  }

  /** Konfigurera belysning + tonemapping på scenen. Returnerar dispose-handle. */
  applyEnvironment(
    scene: THREE.Scene,
    renderer: THREE.WebGLRenderer,
    buildingBBox?: THREE.Box3,
  ): { dispose: () => void } {
    return LightingRig.apply(scene, renderer, { bbox: buildingBBox });
  }

  // ── Validering — logga warnings, krascha aldrig ──────────────────────────
  private static validateOrWarn(spec: HouseGeometry3D): void {
    const b = spec.building;
    if (!b || b.widthM <= 0 || b.depthM <= 0) {
      console.warn("[SceneBuilder] Invalid building dimensions; using defaults");
    }
    if (b && b.floors < 1) {
      console.warn("[SceneBuilder] floors < 1; clamped at runtime");
    }
    if (spec.roof?.pitchDeg !== undefined && (spec.roof.pitchDeg < 0 || spec.roof.pitchDeg > 60)) {
      console.warn(`[SceneBuilder] pitchDeg ${spec.roof.pitchDeg} out of range (0..60)`);
    }
    if (spec.roofPitchDegrees !== undefined && (spec.roofPitchDegrees < 0 || spec.roofPitchDegrees > 60)) {
      console.warn(`[SceneBuilder] roofPitchDegrees ${spec.roofPitchDegrees} out of range (0..60)`);
    }
  }
}
