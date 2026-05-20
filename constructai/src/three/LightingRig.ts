// constructai/src/three/LightingRig.ts
//
// Belysning + tonemapping. HDRI-laddning är BORTLYFT — den hanteras av drei
// `<Environment>` / `<Sky>` i House3DViewer.tsx för säker suspense-baserad
// laddning utan kraschrisk. Här behåller vi:
//   - renderer-konfiguration (ACES, sRGB, PCFSoft)
//   - RoomEnvironment som scene.environment så att glas + metall får
//     riktiga reflektioner även utan HDRI-fil
//   - sol + hemisphere + fill-light (de "fysiska" ljuskällorna)

import * as THREE from "three";
import { RoomEnvironment } from "three/examples/jsm/environments/RoomEnvironment.js";

interface LightingOptions {
  /** Byggnadens bounding box i världen — används för shadow-frustum. */
  bbox?: THREE.Box3;
  /** Solriktning (default upper-right-back). */
  sunDirection?: THREE.Vector3;
}

export class LightingRig {
  private static currentEnvMap: THREE.Texture | null = null;

  /**
   * Konfigurera renderer + scen + lights. Idempotent: säker att anropa flera
   * gånger; tidigare resurser disposas via returnerad handle.
   *
   * Uppgradera till HDRI-baserad belysning genom att istället montera
   * `<Environment files="/hdri/env.hdr" />` i House3DViewer.tsx — den
   * skriver över scene.environment och åsidosätter RoomEnvironment här.
   */
  static apply(
    scene: THREE.Scene,
    renderer: THREE.WebGLRenderer,
    opts: LightingOptions = {},
  ): { dispose: () => void } {
    LightingRig.configureRenderer(renderer);
    LightingRig.applyRoomEnvironment(scene, renderer);
    // IBL-bidrag från scene.environment (RoomEnvironment PMREM eller HDRI):
    // 1.0 låter glasmaterial med envMapIntensity få faktiska reflexioner.
    // Övriga material med metalness=0 påverkas knappt eftersom de inte
    // har specular envMap-respons.
    scene.environmentIntensity = 1.0;

    // Distance fog matchar Sky-gradientens horisontfärg så vita banden vid
    // horisonten suddas ut istället för att visa skarp dome-kant.
    scene.fog = new THREE.Fog(0x87CEEB, 100, 800);

    // Fotografisk arkitekturbelysning: stark sol från vänster-bak (eftermiddag),
    // mjukt himmelsljus, svag fyllning framifrån, hög ambient bas. Skuggor
    // aktiverade igen för riktig fotokänsla.
    const sun = LightingRig.createSun(opts.bbox);
    const hemi = LightingRig.createHemisphere();
    const fill = LightingRig.createFillLight();
    const ambient = new THREE.AmbientLight(0xffffff, 0.25);

    scene.add(sun);
    if (sun.target) scene.add(sun.target);
    scene.add(hemi);
    scene.add(fill);
    scene.add(ambient);

    return {
      dispose: () => {
        scene.remove(sun);
        if (sun.target) scene.remove(sun.target);
        scene.remove(hemi);
        scene.remove(fill);
        scene.remove(ambient);
        sun.shadow.map?.dispose();
        if (LightingRig.currentEnvMap) {
          LightingRig.currentEnvMap.dispose();
          LightingRig.currentEnvMap = null;
        }
      },
    };
  }

  private static configureRenderer(renderer: THREE.WebGLRenderer): void {
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = 0.6;
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  }

  // RoomEnvironment kräver ingen extern fil och kan inte krascha. Genererar
  // en PMREM som scen.environment så att MeshPhysicalMaterial.transmission
  // får korrekta IBL-reflektioner i glas.
  private static applyRoomEnvironment(
    scene: THREE.Scene,
    renderer: THREE.WebGLRenderer,
  ): void {
    const pmrem = new THREE.PMREMGenerator(renderer);
    try {
      const roomEnv = new RoomEnvironment();
      const envTex = pmrem.fromScene(roomEnv, 0.04).texture;
      scene.environment = envTex;
      if (LightingRig.currentEnvMap && LightingRig.currentEnvMap !== envTex) {
        LightingRig.currentEnvMap.dispose();
      }
      LightingRig.currentEnvMap = envTex;
    } finally {
      pmrem.dispose();
    }
  }

  private static createHemisphere(): THREE.HemisphereLight {
    return new THREE.HemisphereLight(0xc8d8f0, 0x3a4a30, 0.8);
  }

  /** Sol — eftermiddagsljus från vänster-bak-sida, fixat shadow-frustum. */
  private static createSun(_bbox?: THREE.Box3): THREE.DirectionalLight {
    const sun = new THREE.DirectionalLight(0xffe8c0, 2.2);
    sun.position.set(-20, 12, 15);
    sun.castShadow = true;
    sun.shadow.mapSize.set(2048, 2048);
    sun.shadow.bias = -0.0002;
    sun.shadow.normalBias = 0.04;

    sun.shadow.camera.left = -25;
    sun.shadow.camera.right = 25;
    sun.shadow.camera.top = 25;
    sun.shadow.camera.bottom = -25;
    sun.shadow.camera.near = 0.5;
    sun.shadow.camera.far = 100;
    sun.shadow.camera.updateProjectionMatrix();
    return sun;
  }

  /** Svag fyllning från framsidan — mjukar upp skuggor på fasaden. */
  private static createFillLight(): THREE.DirectionalLight {
    const fill = new THREE.DirectionalLight(0xe0e8f0, 0.4);
    fill.position.set(15, 8, 20);
    fill.castShadow = false;
    return fill;
  }
}
