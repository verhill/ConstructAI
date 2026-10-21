import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import App from './App.tsx'
import "./index.css";
import * as THREE from "three";
import { TextureLoader } from "../three/textures/TextureLoader";

// ── PBR-texturer i public/textures/ ──────────────────────────────────────────
// Sets måste matcha applyMaps baseUrls i MaterialLibrary.ts.
// applyMaps lägger automatiskt på _color.jpg / _normal.jpg / _roughness.jpg.
const PBR_TEXTURE_SETS: Record<string, string> = {
  white_plaster:        "/textures/plaster_white",
  dark_metal:           "/textures/metal_standing_seam",
  metal_plates:         "/textures/metal_plates",
  roof_metal:           "/textures/roof_metal",
  wood_dark:            "/textures/wood_dark",
  grass:                "/textures/grass",
  gravel:               "/textures/gravel",
  stone_grey:           "/textures/stone_grey",
  plaster_beige:        "/textures/plaster_beige",
  window_frame:         "/textures/window_frame",
  door_wood:            "/textures/door_wood",
  door_wood_light:      "/textures/door_wood_light",
};

const PBR_PATHS = Object.values(PBR_TEXTURE_SETS).flatMap(base => [
  `${base}_color.jpg`,
  `${base}_normal.jpg`,
  `${base}_roughness.jpg`,
]);

TextureLoader.registerAvailable(...PBR_PATHS);
console.info(
  `[TextureLoader] registered ${PBR_PATHS.length} paths across ${Object.keys(PBR_TEXTURE_SETS).length} sets:`,
  PBR_TEXTURE_SETS,
);

// Eager preload — triggar GET-requesten direkt vid app-start så texturerna
// dyker upp i DevTools Network omedelbart, inte först när första huset byggs.
// Color-maps måste vara sRGB; normal/roughness är linjära (default).
TextureLoader.preload({
  colorSpaceFor: (p) => p.endsWith("_color.jpg") ? THREE.SRGBColorSpace : undefined,
});


createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
