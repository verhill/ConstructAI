// constructai/src/three/MaterialLibrary.ts
//
// PBR-materialfabrik. Varje metod returnerar en NY instans så vi kan tinta
// individuellt per byggnad. När TextureLoader får registrerade texturer
// appliceras de automatiskt; annars renderas materialet som tinted flat PBR.

import * as THREE from "three";
import { TextureLoader } from "./textures/TextureLoader";

export type ExteriorMaterialKey =
  | "white_plaster"
  | "red_panel"
  | "grey_render"
  | "wood_dark"
  | "beige_plaster"
  | "wood_siding_dark"
  | "brick_red"
  | "concrete_plaster"
  | "metal_cladding";

export type AccentMaterialKey =
  | "wood_vertical"
  | "wood_horizontal"
  | "stone_grey";

export type RoofMaterialKey =
  | "dark_metal"
  | "red_tile"
  | "black_tile"
  | "concrete_grey"
  | "roof_tile"
  | "roof_asphalt";

export type WindowStyleKey =
  | "modern_large"
  | "traditional"
  | "narrow_horizontal";

export const EXTERIOR_MATERIALS: readonly ExteriorMaterialKey[] = [
  "white_plaster", "red_panel", "grey_render", "wood_dark", "beige_plaster",
  "wood_siding_dark", "brick_red", "concrete_plaster", "metal_cladding",
] as const;

export const ACCENT_MATERIALS: readonly AccentMaterialKey[] = [
  "wood_vertical", "wood_horizontal", "stone_grey",
] as const;

export const ROOF_MATERIALS: readonly RoofMaterialKey[] = [
  "dark_metal", "red_tile", "black_tile", "concrete_grey", "roof_tile", "roof_asphalt",
] as const;

export const WINDOW_STYLES: readonly WindowStyleKey[] = [
  "modern_large", "traditional", "narrow_horizontal",
] as const;

// ── Helper ───────────────────────────────────────────────────────────────────
function applyMaps(
  mat: THREE.MeshStandardMaterial,
  baseUrl: string,
  uvRepeat = 1,
): void {
  const color = TextureLoader.tryLoad(`${baseUrl}_color.jpg`, {
    colorSpace: THREE.SRGBColorSpace,
  });
  const normal = TextureLoader.tryLoad(`${baseUrl}_normal.jpg`);
  const rough = TextureLoader.tryLoad(`${baseUrl}_roughness.jpg`);

  // ── DIAG: visar exakt vilka maps applyMaps lyckades hämta ─────────────────
  console.log(
    `[diag] applyMaps(${baseUrl}) repeat=${uvRepeat}`,
    { color: !!color, normal: !!normal, rough: !!rough },
  );

  if (color) {
    color.repeat.set(uvRepeat, uvRepeat);
    mat.map = color;
  }
  if (normal) {
    normal.repeat.set(uvRepeat, uvRepeat);
    mat.normalMap = normal;
  }
  if (rough) {
    rough.repeat.set(uvRepeat, uvRepeat);
    mat.roughnessMap = rough;
  }
}

export class MaterialLibrary {
  // ── Walls (plaster / panel) ───────────────────────────────────────────────
  static wallWhitePlaster(tint?: string): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: tint ?? "#f1ede4",
      roughness: 0.85,
      metalness: 0.0,
    });
    applyMaps(m, "/textures/plaster_white", 2.5);
    return m;
  }

  static wallBeigePlaster(tint?: string): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: tint ?? "#d8c7a4",
      roughness: 0.88,
      metalness: 0.0,
    });
    applyMaps(m, "/textures/plaster_beige", 2.5);
    return m;
  }

  static wallGreyRender(tint?: string): THREE.MeshStandardMaterial {
    // Ingen render-textur registrerad — flat färg.
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#8a8d8c",
      roughness: 0.92,
      metalness: 0.0,
    });
  }

  // ── Facades (panel / wood) ────────────────────────────────────────────────
  static facadeRedPanel(tint?: string): THREE.MeshStandardMaterial {
    // Ingen panel-textur registrerad — flat färg.
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#8a2e2a",
      roughness: 0.75,
      metalness: 0.0,
    });
  }

  static facadeWoodDark(tint?: string): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: tint ?? "#3a2a1f",
      roughness: 0.72,
      metalness: 0.0,
    });
    applyMaps(m, "/textures/wood_dark", 1.5);
    return m;
  }

  static facadeWoodSidingDark(tint?: string): THREE.MeshStandardMaterial {
    const loader = new THREE.TextureLoader();
    const colorTex     = loader.load("/textures/WoodSiding008_2K-JPG_Color.jpg");
    const normalTex    = loader.load("/textures/WoodSiding008_2K-JPG_NormalGL.jpg");
    const roughnessTex = loader.load("/textures/WoodSiding008_2K-JPG_Roughness.jpg");

    // Repeat + 90° rotation → horisontella plankor blir vertikala (golv→tak).
    // repeatU styr vertikal densitet, repeatV styr antal plankor i bredd.
    for (const tex of [colorTex, normalTex, roughnessTex]) {
      tex.wrapS      = THREE.RepeatWrapping;
      tex.wrapT      = THREE.RepeatWrapping;
      tex.rotation   = Math.PI / 2;
      tex.center.set(0.5, 0.5);
      tex.repeat.set(3, 5);
      tex.anisotropy = 8;
    }
    colorTex.colorSpace = THREE.SRGBColorSpace;

    const m = new THREE.MeshStandardMaterial({
      color:        tint ?? "#2a1e14",
      roughness:    0.85,
      metalness:    0.0,
      map:          colorTex,
      normalMap:    normalTex,
      roughnessMap: roughnessTex,
    });
    if (m.normalMap) m.normalScale.set(1.5, 1.5);
    return m;
  }

  static facadeBrickRed(tint?: string): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#8b4040",
      roughness: 0.9,
      metalness: 0.0,
    });
  }

  static facadeConcretePlaster(tint?: string): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#d4cfc8",
      roughness: 0.85,
      metalness: 0.0,
    });
  }

  static facadeMetalCladding(tint?: string): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#7a8a90",
      roughness: 0.3,
      metalness: 0.6,
    });
  }

  // ── Accent strips ─────────────────────────────────────────────────────────
  static accentWoodVertical(tint?: string): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: tint ?? "#5a4632",
      roughness: 0.78,
      metalness: 0.0,
    });
    // Fallback: vertikal/horisontell variant är inte separat textur än.
    applyMaps(m, "/textures/wood_dark", 2.0);
    return m;
  }

  static accentWoodHorizontal(tint?: string): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: tint ?? "#5a4632",
      roughness: 0.78,
      metalness: 0.0,
    });
    applyMaps(m, "/textures/wood_dark", 2.0);
    return m;
  }

  static accentStoneGrey(tint?: string): THREE.MeshStandardMaterial {
    // Används både för accent-band och fundament-slab/plinth (via
    // VolumeFactory.buildFoundation som anropar denna metod).
    const m = new THREE.MeshStandardMaterial({
      color: tint ?? "#6e6f6c",
      roughness: 0.95,
      metalness: 0.0,
    });
    applyMaps(m, "/textures/stone_grey", 2.0);
    return m;
  }

  // ── Roof materials ────────────────────────────────────────────────────────
  // Standing-seam metal — viktigt för svensk estetik. Subtle metalness ger
  // korrekt reflektans utan att se "blank" ut.
  static roofDarkMetal(tint?: string): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: tint ?? "#4f5360",
      // Sänkt roughness (0.55) ger normalMap chans att skugga mot den mjuka
      // DirectionalLight som LightingRig sätter — utan att producera hot
      // spots eftersom spec-loben förblir bred. metalness 0.15 ger en lätt
      // metallisk identitet utan att bli "blank".
      roughness: 0.55,
      metalness: 0.15,
      side: THREE.DoubleSide,
    });
    applyMaps(m, "/textures/roof_metal", 6.0);
    // Förstärk normalMap-amplituden så taket-struktur syns tydligt även
    // med mjuk DirectionalLight + tystad scene.environmentIntensity.
    if (m.normalMap) m.normalScale.set(2.5, 2.5);
    return m;
  }

  static roofRedTile(tint?: string): THREE.MeshStandardMaterial {
    // Ingen tegel-textur registrerad — flat färg.
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#a64523",
      roughness: 0.85,
      metalness: 0.0,
      side: THREE.DoubleSide,
    });
  }

  static roofBlackTile(tint?: string): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#1a1c1f",
      roughness: 0.78,
      metalness: 0.0,
      side: THREE.DoubleSide,
    });
  }

  static roofConcreteGrey(tint?: string): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#5d6064",
      roughness: 0.88,
      metalness: 0.0,
      side: THREE.DoubleSide,
    });
  }

  static roofTile(tint?: string): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#7a4a30",
      roughness: 0.9,
      metalness: 0.0,
      side: THREE.DoubleSide,
    });
  }

  static roofAsphalt(tint?: string): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#2a2a2a",
      roughness: 0.95,
      metalness: 0.0,
      side: THREE.DoubleSide,
    });
  }

  // ── Glass & frame ─────────────────────────────────────────────────────────
  // MeshPhysicalMaterial med transmission ger genuint glas — inte bara opacity.
  static glassClear(): THREE.MeshPhysicalMaterial {
    return new THREE.MeshPhysicalMaterial({
      color: "#dce8ee",
      roughness: 0.05,
      metalness: 0.0,
      transmission: 0.6,
      thickness: 0.5,
      ior: 1.45,
      transparent: true,
      opacity: 0.95,
      envMapIntensity: 1.0,
    });
  }

  static windowFrameDark(tint?: string): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: tint ?? "#1c1d20",
      roughness: 0.35,
      metalness: 0.0,
    });
    applyMaps(m, "/textures/window_frame", 1.0);
    return m;
  }

  static windowFrameWhite(tint?: string): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#f0eee8",
      roughness: 0.4,
      metalness: 0.0,
    });
  }

  // ── Doors ────────────────────────────────────────────────────────────────
  static doorWood(tint?: string): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: tint ?? "#3b2516",
      roughness: 0.75,
      metalness: 0.0,
    });
    applyMaps(m, "/textures/door_wood", 1.0);
    return m;
  }

  static doorWoodLight(tint?: string): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: new THREE.Color(tint ?? "#c8a87a"),
      roughness: 0.7,
      metalness: 0.0,
    });
    applyMaps(m, "/textures/door_wood_light", 1.0);
    return m;
  }

  static doorDarkMetal(tint?: string): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: tint ?? "#2a2c2f",
      roughness: 0.3,
      metalness: 0.0,
    });
  }

  // ── Ground ────────────────────────────────────────────────────────────────
  static groundGrass(): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: "#5e8a48",
      roughness: 1.0,
      metalness: 0.0,
    });
    applyMaps(m, "/textures/grass", 25);
    return m;
  }

  static groundGravel(): THREE.MeshStandardMaterial {
    const m = new THREE.MeshStandardMaterial({
      color: "#9a948a",
      roughness: 1.0,
      metalness: 0.0,
    });
    applyMaps(m, "/textures/gravel", 10);
    return m;
  }

  // ── Vegetation ────────────────────────────────────────────────────────────
  static birchBark(): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: "#e8e3d8",
      roughness: 0.9,
      metalness: 0.0,
    });
  }

  static foliage(): THREE.MeshStandardMaterial {
    return new THREE.MeshStandardMaterial({
      color: "#4a7236",
      roughness: 0.95,
      metalness: 0.0,
    });
  }

  // ── Dispatcher ────────────────────────────────────────────────────────────
  static exterior(key: ExteriorMaterialKey, tint?: string): THREE.MeshStandardMaterial {
    switch (key) {
      case "white_plaster":  return MaterialLibrary.wallWhitePlaster(tint);
      case "beige_plaster":  return MaterialLibrary.wallBeigePlaster(tint);
      case "grey_render":    return MaterialLibrary.wallGreyRender(tint);
      case "red_panel":      return MaterialLibrary.facadeRedPanel(tint);
      case "wood_dark":          return MaterialLibrary.facadeWoodDark(tint);
      case "wood_siding_dark":   return MaterialLibrary.facadeWoodSidingDark(tint);
      case "brick_red":          return MaterialLibrary.facadeBrickRed(tint);
      case "concrete_plaster":   return MaterialLibrary.facadeConcretePlaster(tint);
      case "metal_cladding":     return MaterialLibrary.facadeMetalCladding(tint);
      default:                   return MaterialLibrary.wallWhitePlaster(tint);
    }
  }

  static accent(key: AccentMaterialKey, tint?: string): THREE.MeshStandardMaterial {
    switch (key) {
      case "wood_vertical":   return MaterialLibrary.accentWoodVertical(tint);
      case "wood_horizontal": return MaterialLibrary.accentWoodHorizontal(tint);
      case "stone_grey":      return MaterialLibrary.accentStoneGrey(tint);
      default:                return MaterialLibrary.accentWoodVertical(tint);
    }
  }

  static roof(key: RoofMaterialKey, tint?: string): THREE.MeshStandardMaterial {
    switch (key) {
      case "dark_metal":     return MaterialLibrary.roofDarkMetal(tint);
      case "red_tile":       return MaterialLibrary.roofRedTile(tint);
      case "black_tile":     return MaterialLibrary.roofBlackTile(tint);
      case "concrete_grey":  return MaterialLibrary.roofConcreteGrey(tint);
      case "roof_tile":      return MaterialLibrary.roofTile(tint);
      case "roof_asphalt":   return MaterialLibrary.roofAsphalt(tint);
      default:               return MaterialLibrary.roofDarkMetal(tint);
    }
  }
}
