export type RoofType = "gabled" | "flat" | "hip" | "shed";
export type RidgeDirection = "longitudinal" | "transverse";

export interface Building3D {
  footprint: string;
  widthM: number;
  depthM: number;
  floors: number;
  floorHeightM: number;
  basementM: number;
  /** L-shape notch corner X ratio (0..1). Default 0.45 when absent. */
  lshapeInnerX?: number;
  /** L-shape notch corner Y ratio (0..1). Default 0.55 when absent. */
  lshapeInnerY?: number;
}

export interface Roof3D {
  type: RoofType;
  pitchDeg: number;
  ridgeDirection: RidgeDirection;
  overhangM: number;
  ridgeHeightM: number;
}

export interface Materials3D {
  facadeColor: string;
  roofColor: string;
  windowColor: string;
  trimColor: string;
  foundationColor: string;
  /** "plaster" | "vertical_cladding" | "horizontal_cladding" | "brick" */
  facadeMaterial?: string;
}

export interface Window3D {
  xRel: number;
  yFloor: number;
  widthRel: number;
  heightRel: number;
}

export interface Door3D {
  wall: string;
  xRel: number;
  widthM: number;
  heightM: number;
  /** Material-variant. Default "wood" (mörkt). Optional opt-in. */
  material?: "wood" | "wood_light";
}

export interface Patio3D {
  wall: string;
  widthM: number;
  depthM: number;
}

export interface Meta3D {
  style: string;
  description: string;
  /** Uppskattat byggår (t.ex. 1985). Undefined om backend ej genererat det. */
  buildYear?: number;
}

/**
 * A secondary architectural volume (wing, porch, annex) positioned relative
 * to the primary building's centre on the XZ plane.
 * offsetX: metres from main-building centre, positive = right (+X).
 * offsetZ: metres from main-building centre, positive = front (+Z).
 */
export interface Volume3D {
  id: string;
  offsetX: number;
  offsetZ: number;
  widthM: number;
  depthM: number;
  floors: number;
  floorHeightM: number;
  roof: Roof3D;
  facades: Record<string, Window3D[]>;
}

// ── Extended PBR / material enums (as const arrays for runtime validation) ───
export const EXTERIOR_MATERIAL_KEYS = [
  "white_plaster", "red_panel", "grey_render", "wood_dark", "beige_plaster",
  "wood_siding_dark", "brick_red", "concrete_plaster", "metal_cladding",
] as const;
export type ExteriorMaterial = (typeof EXTERIOR_MATERIAL_KEYS)[number];

export const ACCENT_MATERIAL_KEYS = [
  "wood_vertical", "wood_horizontal", "stone_grey",
] as const;
export type AccentMaterial = (typeof ACCENT_MATERIAL_KEYS)[number];

export const ROOF_MATERIAL_KEYS = [
  "dark_metal", "red_tile", "black_tile", "concrete_grey", "roof_tile", "roof_asphalt",
] as const;
export type RoofMaterial = (typeof ROOF_MATERIAL_KEYS)[number];

export const WINDOW_STYLE_KEYS = [
  "modern_large", "traditional", "narrow_horizontal",
] as const;
export type WindowStyle = (typeof WINDOW_STYLE_KEYS)[number];

export const GROUND_TYPE_KEYS = ["grass", "gravel", "mixed"] as const;
export type GroundType = (typeof GROUND_TYPE_KEYS)[number];

export const ENTRANCE_SIDE_KEYS = ["front", "back", "left", "right"] as const;
export type EntranceSide = (typeof ENTRANCE_SIDE_KEYS)[number];

export interface Entrance3D {
  volumeIndex: number;
  side: EntranceSide;
  hasCanopy: boolean;
}

export interface Environment3D {
  groundType: GroundType;
  hasTrees: boolean;
  treeCount?: number;
}

export interface HouseGeometry3D {
  building: Building3D;
  roof: Roof3D;
  materials: Materials3D;
  /** C# serializes as { "front": Window3D[], "back": Window3D[], ... } */
  facades: Record<string, Window3D[]>;
  /** Secondary architectural volumes (wings, porches). Optional for backwards compat. */
  volumes?: Volume3D[];
  door?: Door3D;
  patio?: Patio3D;
  meta: Meta3D;

  // ── Extended fidelity fields (all optional for backward compat) ────────────
  // Når dessa saknas härleder SpecResolver sensible defaults från hex-färger
  // + facadeMaterial-strängen, så att äldre backend-output fortfarande renderas.
  exteriorMaterial?: ExteriorMaterial;
  accentMaterial?: AccentMaterial;
  accentVolumeIndices?: number[];
  roofMaterial?: RoofMaterial;
  /** Lutning 25–50, default 35. Om både denna och roof.pitchDeg sätts vinner denna. */
  roofPitchDegrees?: number;
  windowStyle?: WindowStyle;
  hasChimney?: boolean;
  hasGutters?: boolean;
  entrance?: Entrance3D;
  environment?: Environment3D;
}

/** Bekvämligshetsalias för utvidgad HouseSpec — symmetri med briefens terminologi. */
export type HouseSpec = HouseGeometry3D;
