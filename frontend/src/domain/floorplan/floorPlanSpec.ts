import type { Vec2 } from "./geometry";

export type RoomType =
  | "hall"
  | "living"
  | "kitchen"
  | "living_kitchen"
  | "wc"
  | "bathroom"
  | "bedroom"
  | "laundry"
  | "storage"
  | "stairs"
  | "circulation"
  | "other";

export type WallSegment = {
  id: string;
  level: 1 | 2;
  a: Vec2;
  b: Vec2;
  thicknessM: number;
  isExterior: boolean;
};

export type DoorSpec = {
  id: string;
  level: 1 | 2;
  wallId: string;
  offsetM: number;
  widthM: number;
  swing: "left" | "right" | "double" | "sliding";
};

export type WindowSpec = {
  id: string;
  level: 1 | 2;
  wallId: string;
  offsetM: number;
  widthM: number;
};

export type RoomPolygon = {
  id: string;
  level: 1 | 2;
  type: RoomType;
  label: string;
  polygon: Vec2[];
  areaM2: number;
};

export type FloorPlanLevel = {
  level: 1 | 2;
  widthM: number;
  depthM: number;

  walls: WallSegment[];
  rooms: RoomPolygon[];
  doors: DoorSpec[];
  windows: WindowSpec[];
};

export type FloorPlanSpec = {
  conceptId: string;
  createdAt: string;
  seed: number;

  levels: FloorPlanLevel[];
};
