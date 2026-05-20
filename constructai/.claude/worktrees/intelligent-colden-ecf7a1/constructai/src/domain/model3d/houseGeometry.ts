export type RoofType = "gabled" | "flat" | "hip" | "shed";
export type RidgeDirection = "longitudinal" | "transverse";

export interface Building3D {
  footprint: string;
  widthM: number;
  depthM: number;
  floors: number;
  floorHeightM: number;
  basementM: number;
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
}

export interface Patio3D {
  wall: string;
  widthM: number;
  depthM: number;
}

export interface Meta3D {
  style: string;
  description: string;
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
}
