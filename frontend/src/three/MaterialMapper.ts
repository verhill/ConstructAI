// constructai/src/three/MaterialMapper.ts
//
// Mappar råa material-strängar från backend (GeneratedPrompt.Facade.PrimaryMaterial,
// Materials3D.facadeMaterial, roof.material) → validerade MaterialLibrary-keys.
// Hanterar synonymer, casing och partiella träffar.

function hexLuminance(hex: string): number {
  const h = hex.replace("#", "");
  if (h.length < 6) return 0.5;
  const r = parseInt(h.slice(0, 2), 16) / 255;
  const g = parseInt(h.slice(2, 4), 16) / 255;
  const b = parseInt(h.slice(4, 6), 16) / 255;
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/**
 * Mappar fasadmaterial-sträng + primärfärg → ExteriorMaterialKey.
 * Returnerar alltid ett giltigt, registrerat key.
 */
export function resolveExteriorKey(primaryMaterial: string, colorHex = ""): string {
  const m = primaryMaterial.toLowerCase().trim();

  if (["wood", "timber", "siding", "cladding", "panel", "stave"].some(k => m.includes(k))) {
    return hexLuminance(colorHex) > 0.55 ? "beige_plaster" : "wood_siding_dark";
  }
  if (["brick", "masonry", "clinker"].some(k => m.includes(k))) {
    return "brick_red";
  }
  if (["plaster", "stucco", "render", "concrete", "cement", "putts"].some(k => m.includes(k))) {
    return "concrete_plaster";
  }
  if (["metal", "steel", "aluminium", "aluminum", "zinc", "copper", "plate"].some(k => m.includes(k))) {
    return "metal_cladding";
  }
  if (["stone", "granite", "limestone"].some(k => m.includes(k))) {
    return "grey_render";
  }

  return "concrete_plaster";
}

/**
 * Mappar takmaterial-sträng + färg → RoofMaterialKey.
 * Returnerar alltid ett giltigt, registrerat key.
 */
export function resolveRoofKey(roofMaterial: string, colorHex = ""): string {
  const m = roofMaterial.toLowerCase().trim();

  if (["metal", "steel", "tin", "zinc", "corrugated", "seam", "plåt"].some(k => m.includes(k))) {
    return "dark_metal";
  }
  if (["tile", "ceramic", "clay", "terracotta", "tegel"].some(k => m.includes(k))) {
    return hexLuminance(colorHex) < 0.15 ? "black_tile" : "roof_tile";
  }
  if (["asphalt", "shingles", "bitumen", "felt"].some(k => m.includes(k))) {
    return "roof_asphalt";
  }
  if (["concrete", "flat", "gravel"].some(k => m.includes(k))) {
    return "concrete_grey";
  }

  return "dark_metal";
}
