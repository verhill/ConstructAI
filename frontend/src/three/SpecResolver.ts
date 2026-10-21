// constructai/src/three/SpecResolver.ts
//
// Översätter mellan utvidgad HouseSpec (material-enums) och materialinstanser.
// När enum-fältet saknas fall back till hex-färg + sensible default-enum.
// Detta gör att äldre backend-output utan nya fält fortfarande fungerar.

import * as THREE from "three";
import { MaterialLibrary } from "./MaterialLibrary";
import type {
  ExteriorMaterialKey,
  AccentMaterialKey,
  RoofMaterialKey,
  WindowStyleKey,
} from "./MaterialLibrary";
import {
  EXTERIOR_MATERIALS, ACCENT_MATERIALS, ROOF_MATERIALS, WINDOW_STYLES,
} from "./MaterialLibrary";
import type { HouseGeometry3D } from "../shared/contracts/houseGeometry";
import { resolveExteriorKey as mapExterior, resolveRoofKey as mapRoof } from "./MaterialMapper";

function isOneOf<T extends string>(value: unknown, allowed: readonly T[]): value is T {
  return typeof value === "string" && allowed.includes(value as T);
}

export function resolveExteriorKey(spec: HouseGeometry3D): ExteriorMaterialKey {
  const key = spec.exteriorMaterial;
  if (isOneOf(key, EXTERIOR_MATERIALS)) return key;
  // Förbättrad fallback via MaterialMapper — hanterar "wood", "brick", "plaster" etc.
  const mapped = mapExterior(
    spec.materials.facadeMaterial ?? "",
    spec.materials.facadeColor ?? "",
  );
  if (isOneOf(mapped, EXTERIOR_MATERIALS)) return mapped;
  return "white_plaster";
}

export function resolveAccentKey(spec: HouseGeometry3D): AccentMaterialKey | null {
  if (isOneOf(spec.accentMaterial, ACCENT_MATERIALS)) return spec.accentMaterial;
  return null;
}

export function resolveRoofKey(spec: HouseGeometry3D): RoofMaterialKey {
  if (isOneOf(spec.roofMaterial, ROOF_MATERIALS)) return spec.roofMaterial;
  // Försök mappa via MaterialMapper om roof.type-strängen liknar ett material-namn
  const roofTypeStr = (spec.roof?.type ?? "").toLowerCase();
  if (roofTypeStr && roofTypeStr !== "flat" && roofTypeStr !== "gabled" &&
      roofTypeStr !== "hip" && roofTypeStr !== "shed") {
    const mapped = mapRoof(roofTypeStr, spec.materials.roofColor ?? "");
    if (isOneOf(mapped, ROOF_MATERIALS)) return mapped;
  }
  // Färgbaserad fallback
  const c = (spec.materials.roofColor ?? "#1f2226").toLowerCase();
  if (c.startsWith("#a") || c.startsWith("#b") || c.startsWith("#c")) return "red_tile";
  if (c.startsWith("#1") || c.startsWith("#2")) return "dark_metal";
  if (c.startsWith("#5") || c.startsWith("#6")) return "concrete_grey";
  return "dark_metal";
}

export function resolveWindowStyle(spec: HouseGeometry3D): WindowStyleKey {
  if (isOneOf(spec.windowStyle, WINDOW_STYLES)) return spec.windowStyle;
  return "modern_large";
}

export function resolveExteriorMaterial(spec: HouseGeometry3D): THREE.MeshStandardMaterial {
  const key = resolveExteriorKey(spec);
  return MaterialLibrary.exterior(key, spec.materials.facadeColor);
}

export function resolveAccentMaterial(
  spec: HouseGeometry3D, fallback: AccentMaterialKey,
): THREE.MeshStandardMaterial {
  const key = resolveAccentKey(spec) ?? fallback;
  return MaterialLibrary.accent(key, spec.materials.trimColor);
}

export function resolveRoofMaterial(spec: HouseGeometry3D): THREE.MeshStandardMaterial {
  const key = resolveRoofKey(spec);
  return MaterialLibrary.roof(key, spec.materials.roofColor);
}
