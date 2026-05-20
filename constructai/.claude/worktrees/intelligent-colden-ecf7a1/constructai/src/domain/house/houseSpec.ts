import type { Side, StairPreference } from "./enums";

export type Footprint = {
  widthM: number;
  depthM: number;
  wallThicknessM: number;
  innerWallThicknessM: number;
};

export type EntranceSpec = {
  side: Side;
  offsetFromLeftM: number;
  widthM: number;
};

export type BalconySpec = {
  level: 2;
  side: Side;
  widthM: number;
  depthM: number;
  offsetFromLeftM: number;
  hasDoor: boolean;
};

export type UserPrefs = {
  bedrooms: number;
  bathrooms: number;
  hasLaundry: boolean;
  hasStorage: boolean;
  openPlanKitchenLiving: boolean;
  stairPreference?: StairPreference;
};

export type HouseSpec = {
  conceptId: string;

  floors: 1 | 2;
  footprint: Footprint;

  frontSide: Side;
  entrance: EntranceSpec;
  balcony?: BalconySpec;

  prefs: UserPrefs;
};
