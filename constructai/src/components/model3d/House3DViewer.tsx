import { Suspense, useMemo, type ReactElement } from "react";
import { Canvas } from "@react-three/fiber";
import { OrbitControls, Sky } from "@react-three/drei";
import * as THREE from "three";
import type {
  HouseGeometry3D,
  Roof3D,
  RoofType,
  Volume3D,
  Door3D,
  Patio3D,
} from "../../domain/model3d/houseGeometry";

// ─── Sun direction shared by Sky + DirectionalLight ───────────────────────────
// Sun from upper-right-back so front-left camera view is well-lit
const SUN: [number, number, number] = [15, 20, 10];

// ─── Helper: hex → THREE.Color ────────────────────────────────────────────────
function hex(color: string): THREE.Color {
  try {
    return new THREE.Color(color);
  } catch {
    return new THREE.Color("#cccccc");
  }
}

// ─── Footprint shapes (normalized 0..1 coords, then scaled) ──────────────────
type Pt = [number, number];

function getFootprintPoints(shapeKey: string): Pt[] {
  switch (shapeKey.toLowerCase()) {
    case "lshape":
      return [
        [0, 0], [1, 0], [1, 1],
        [0.5, 1], [0.5, 0.425], [0, 0.425],
      ];
    case "ushape":
      return [
        [0, 0], [1, 0], [1, 1],
        [0.667, 1], [0.667, 0.4], [0.333, 0.4],
        [0.333, 1], [0, 1],
      ];
    case "square":
      return [[0, 0], [1, 0], [1, 1], [0, 1]];
    default:
      return [[0, 0], [1, 0], [1, 1], [0, 1]];
  }
}

// ─── Canvas cladding texture builder ─────────────────────────────────────────
// Returns a CanvasTexture with board lines / brick pattern on a base color.
// Texel space: 256×512 px, intended to be tiled via repeat.set().
function buildCladdingTexture(
  baseColor: string,
  lineColor: string,
  type: string,
): THREE.CanvasTexture {
  const CW = 256, CH = 512;
  const canvas = document.createElement("canvas");
  canvas.width = CW;
  canvas.height = CH;
  const ctx = canvas.getContext("2d")!;

  // Fill base facade colour
  ctx.fillStyle = `#${new THREE.Color(baseColor).getHexString()}`;
  ctx.fillRect(0, 0, CW, CH);

  if (type === "vertical_cladding") {
    // Vertical board joints ~15 cm wide — one tile = 1.5 m = ~10 boards
    const sp = 24; // px between joints
    // Dark shadow on left edge of each joint
    ctx.strokeStyle = `rgba(0,0,0,0.20)`;
    ctx.lineWidth = 2;
    for (let x = sp; x < CW; x += sp) {
      ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, CH); ctx.stroke();
    }
    // Lighter highlight on right edge
    ctx.strokeStyle = `rgba(255,255,255,0.08)`;
    ctx.lineWidth = 1;
    for (let x = sp; x < CW; x += sp) {
      ctx.beginPath(); ctx.moveTo(x + 2, 0); ctx.lineTo(x + 2, CH); ctx.stroke();
    }
  } else if (type === "horizontal_cladding") {
    // Horizontal lap-siding boards
    const sp = 26;
    ctx.strokeStyle = `rgba(0,0,0,0.18)`;
    ctx.lineWidth = 2;
    for (let y = sp; y < CH; y += sp) {
      ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(CW, y); ctx.stroke();
    }
  } else if (type === "brick") {
    const bH = 30, bW = 90, mort = 4;
    const mortHex = `#${new THREE.Color(lineColor).getHexString()}`;
    ctx.strokeStyle = mortHex;
    ctx.lineWidth = mort;
    for (let row = 0; row * bH < CH; row++) {
      const off = (row % 2) * (bW / 2);
      for (let x = -bW + off; x < CW + bW; x += bW) {
        ctx.strokeRect(x + mort, row * bH + mort, bW - mort * 2, bH - mort * 2);
      }
    }
  }

  const tex = new THREE.CanvasTexture(canvas);
  tex.wrapS = THREE.RepeatWrapping;
  tex.wrapT = THREE.RepeatWrapping;
  return tex;
}

// ─── Facade material with optional cladding texture ──────────────────────────
interface FacadeBodyMatProps {
  color: string;
  facadeMaterial?: string;
  trimColor: string;
  W: number;
  H: number;
}

function FacadeBodyMat({ color, facadeMaterial, trimColor, W, H }: FacadeBodyMatProps) {
  const tex = useMemo(() => {
    if (!facadeMaterial || facadeMaterial === "plaster") return null;
    const t = buildCladdingTexture(color, trimColor, facadeMaterial);
    // 1 tile ≈ 1.5 m of physical space; scale texture to building dimensions
    t.repeat.set(Math.max(0.5, W / 1.5), Math.max(0.5, H / 1.5));
    return t;
  }, [color, facadeMaterial, trimColor, W, H]);

  return tex
    ? <meshStandardMaterial map={tex} roughness={0.85} metalness={0.0} />
    : <meshStandardMaterial color={hex(color)} roughness={0.85} metalness={0.0} />;
}

// ─── Shared PBR material helpers ──────────────────────────────────────────────
function RoofMat({ color }: { color: string }) {
  return <meshStandardMaterial color={hex(color)} roughness={0.9} metalness={0.0} side={THREE.DoubleSide} />;
}

function TrimMat({ color }: { color: string }) {
  return <meshStandardMaterial color={hex(color)} roughness={0.3} metalness={0.05} />;
}

/** Glass: fixed sky-blue tint, always semi-transparent */
function GlassMat() {
  return (
    <meshStandardMaterial
      color={new THREE.Color("#a8c8d8")}
      roughness={0.05}
      metalness={0.1}
      transparent
      opacity={0.6}
    />
  );
}

function ConcreteMat({ color }: { color: string }) {
  return <meshStandardMaterial color={hex(color)} roughness={0.95} metalness={0.0} />;
}

// ─── Window frame + glass ────────────────────────────────────────────────────
interface WindowGroupProps {
  spanW: number;
  winH: number;
  /** Frame colour — caller decides warm-wood vs trim */
  frameColor: string;
}

function WindowGroup({ spanW, winH, frameColor }: WindowGroupProps) {
  const wd = 0.09;
  const ft = Math.max(0.04, Math.min(0.08, spanW * 0.09));

  return (
    <group>
      {/* Top header */}
      <mesh position={[0, winH / 2 + ft / 2, 0]} castShadow>
        <boxGeometry args={[spanW + ft * 2, ft, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      {/* Bottom sill */}
      <mesh position={[0, -(winH / 2 + ft / 2), 0]} castShadow>
        <boxGeometry args={[spanW + ft * 2, ft, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      {/* Left jamb */}
      <mesh position={[-(spanW / 2 + ft / 2), 0, 0]} castShadow>
        <boxGeometry args={[ft, winH + ft * 2, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      {/* Right jamb */}
      <mesh position={[spanW / 2 + ft / 2, 0, 0]} castShadow>
        <boxGeometry args={[ft, winH + ft * 2, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      {/* Glass pane */}
      <mesh position={[0, 0, -0.02]}>
        <boxGeometry args={[spanW - ft * 0.5, winH - ft * 0.5, 0.04]} />
        <GlassMat />
      </mesh>
    </group>
  );
}

// ─── Building body ────────────────────────────────────────────────────────────

/** Rectangular / square footprint — uses BoxGeometry for clean UV-mapped cladding */
function RectBuildingBody({ geometry }: { geometry: HouseGeometry3D }) {
  const { building, materials } = geometry;
  const W = building.widthM;
  const D = building.depthM;
  const H = building.floors * building.floorHeightM;

  return (
    <mesh position={[0, building.basementM + H / 2, 0]} castShadow receiveShadow>
      <boxGeometry args={[W, H, D]} />
      <FacadeBodyMat
        color={materials.facadeColor}
        facadeMaterial={materials.facadeMaterial}
        trimColor={materials.trimColor}
        W={W}
        H={H}
      />
    </mesh>
  );
}

/** Non-rectangular footprint (lshape, ushape) — uses ExtrudeGeometry */
function ExtrudedBuildingBody({ geometry }: { geometry: HouseGeometry3D }) {
  const { building, materials } = geometry;
  const W = building.widthM;
  const D = building.depthM;
  const H = building.floors * building.floorHeightM;

  const shape = useMemo(() => {
    const pts = getFootprintPoints(building.footprint);
    const s = new THREE.Shape();
    pts.forEach(([x, z], i) => {
      const px = (x - 0.5) * W;
      const pz = (z - 0.5) * D;
      if (i === 0) s.moveTo(px, pz);
      else s.lineTo(px, pz);
    });
    s.closePath();
    return s;
  }, [building.footprint, W, D]);

  const geom = useMemo(() => {
    const g = new THREE.ExtrudeGeometry(shape, { depth: H, bevelEnabled: false });
    g.rotateX(-Math.PI / 2);
    return g;
  }, [shape, H]);

  return (
    <mesh geometry={geom} castShadow receiveShadow position={[0, building.basementM, 0]}>
      <meshStandardMaterial color={hex(materials.facadeColor)} roughness={0.85} metalness={0.0} />
    </mesh>
  );
}

function BuildingBody({ geometry }: { geometry: HouseGeometry3D }) {
  const fp = geometry.building.footprint.toLowerCase();
  if (fp === "rectangle" || fp === "square") {
    return <RectBuildingBody geometry={geometry} />;
  }
  return <ExtrudedBuildingBody geometry={geometry} />;
}

// ─── Floor separator bands ────────────────────────────────────────────────────
function FloorBands({ geometry }: { geometry: HouseGeometry3D }) {
  const { building, materials } = geometry;
  if (building.floors < 2) return null;

  const bandH = 0.12;
  const protrusion = 0.08;
  const W = building.widthM + protrusion;
  const D = building.depthM + protrusion;

  const shape = useMemo(() => {
    const pts = getFootprintPoints(building.footprint);
    const s = new THREE.Shape();
    pts.forEach(([x, z], i) => {
      const px = (x - 0.5) * W;
      const pz = (z - 0.5) * D;
      if (i === 0) s.moveTo(px, pz);
      else s.lineTo(px, pz);
    });
    s.closePath();
    return s;
  }, [building.footprint, W, D]);

  const geom = useMemo(() => {
    const g = new THREE.ExtrudeGeometry(shape, { depth: bandH, bevelEnabled: false });
    g.rotateX(-Math.PI / 2);
    return g;
  }, [shape, bandH]);

  return (
    <>
      {Array.from({ length: building.floors - 1 }, (_, i) => {
        const y = building.basementM + (i + 1) * building.floorHeightM - bandH / 2;
        return (
          <mesh key={i} geometry={geom} position={[0, y, 0]} castShadow receiveShadow>
            <TrimMat color={materials.trimColor} />
          </mesh>
        );
      })}
    </>
  );
}

// ─── Basement / Foundation ────────────────────────────────────────────────────
function Foundation({ geometry }: { geometry: HouseGeometry3D }) {
  const { building, materials } = geometry;
  const W = building.widthM * 1.02;
  const D = building.depthM * 1.02;
  const bH = building.basementM;
  if (!bH || bH <= 0) return null;

  const shape = useMemo(() => {
    const pts = getFootprintPoints(building.footprint);
    const s = new THREE.Shape();
    pts.forEach(([x, z], i) => {
      const px = (x - 0.5) * W;
      const pz = (z - 0.5) * D;
      if (i === 0) s.moveTo(px, pz);
      else s.lineTo(px, pz);
    });
    s.closePath();
    return s;
  }, [building.footprint, W, D]);

  const geom = useMemo(() => {
    const g = new THREE.ExtrudeGeometry(shape, { depth: bH, bevelEnabled: false });
    g.rotateX(-Math.PI / 2);
    return g;
  }, [shape, bH]);

  return (
    <mesh geometry={geom} position={[0, 0, 0]} castShadow receiveShadow>
      <ConcreteMat color={materials.foundationColor} />
    </mesh>
  );
}

// ─── Roof mesh with overhang support ─────────────────────────────────────────
interface RoofMeshProps {
  W: number;
  D: number;
  wallH: number;
  roof: Roof3D;
  roofColor: string;
  footprint?: string;
  offsetX?: number;
  offsetZ?: number;
}

function FlatRoofMesh({
  W, D, wallH, footprint, roofColor, offsetX, offsetZ,
}: {
  W: number; D: number; wallH: number; footprint: string;
  roofColor: string; offsetX: number; offsetZ: number;
}) {
  const geom = useMemo(() => {
    const pts = getFootprintPoints(footprint);
    const s = new THREE.Shape();
    pts.forEach(([x, z], i) => {
      const px = (x - 0.5) * W;
      const pz = (z - 0.5) * D;
      if (i === 0) s.moveTo(px, pz);
      else s.lineTo(px, pz);
    });
    s.closePath();
    const g = new THREE.ExtrudeGeometry(s, { depth: 0.25, bevelEnabled: false });
    g.rotateX(-Math.PI / 2);
    return g;
  }, [footprint, W, D]);

  return (
    <mesh geometry={geom} position={[offsetX, wallH, offsetZ]} castShadow>
      <RoofMat color={roofColor} />
    </mesh>
  );
}

function RoofMesh({
  W, D, wallH, roof, roofColor,
  footprint = "rectangle", offsetX = 0, offsetZ = 0,
}: RoofMeshProps) {
  const ridgeH = roof.ridgeHeightM;
  const mat = <RoofMat color={roofColor} />;

  const halfW = W / 2;
  const halfD = D / 2;
  // Overhang: eave extension beyond the wall face
  const oh = Math.max(0, roof.overhangM ?? 0);

  const isLongitudinal = roof.ridgeDirection === "longitudinal";

  switch (roof.type as RoofType) {
    case "flat": {
      return (
        <FlatRoofMesh
          W={W} D={D} wallH={wallH} footprint={footprint}
          roofColor={roofColor} offsetX={offsetX} offsetZ={offsetZ}
        />
      );
    }

    case "shed": {
      const highH = wallH + ridgeH;
      const lowH  = wallH;
      const eW = halfW + oh;
      const eD = halfD + oh;
      const verts = new Float32Array([
        -eW, lowH,  +eD,
        +eW, lowH,  +eD,
        +eW, highH, -eD,
        -eW, highH, -eD,
      ]);
      const idx = new Uint16Array([0, 1, 2, 0, 2, 3]);
      const g = new THREE.BufferGeometry();
      g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
      g.setIndex(new THREE.BufferAttribute(idx, 1));
      g.computeVertexNormals();
      return (
        <group position={[offsetX, 0, offsetZ]}>
          <mesh geometry={g} castShadow>{mat}</mesh>
        </group>
      );
    }

    case "hip": {
      const useLongHip = isLongitudinal || (roof.ridgeDirection !== "transverse" && W >= D);
      const eW = halfW + oh;
      const eD = halfD + oh;

      if (useLongHip) {
        const ridgeHalfLen = Math.max(0.4, eW - eD);
        const verts = new Float32Array([
          // Front slope
          -eW,            wallH,          +eD,
          +eW,            wallH,          +eD,
          +ridgeHalfLen,  wallH + ridgeH, 0,
          -ridgeHalfLen,  wallH + ridgeH, 0,
          // Back slope
          +eW,            wallH,          -eD,
          -eW,            wallH,          -eD,
          -ridgeHalfLen,  wallH + ridgeH, 0,
          +ridgeHalfLen,  wallH + ridgeH, 0,
          // Left hip
          -eW,            wallH,          +eD,
          -eW,            wallH,          -eD,
          -ridgeHalfLen,  wallH + ridgeH, 0,
          // Right hip
          +eW,            wallH,          -eD,
          +eW,            wallH,          +eD,
          +ridgeHalfLen,  wallH + ridgeH, 0,
        ]);
        const idx = new Uint16Array([
          0, 1, 2,  0, 2, 3,
          4, 5, 6,  4, 6, 7,
          8, 9, 10,
          11, 12, 13,
        ]);
        const g = new THREE.BufferGeometry();
        g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
        g.setIndex(new THREE.BufferAttribute(idx, 1));
        g.computeVertexNormals();
        return (
          <group position={[offsetX, 0, offsetZ]}>
            <mesh geometry={g} castShadow>{mat}</mesh>
          </group>
        );
      } else {
        const ridgeHalfLen = Math.max(0.4, eD - eW);
        const verts = new Float32Array([
          // Front hip
          -eW, wallH,          +eD,
          +eW, wallH,          +eD,
          0,   wallH + ridgeH, +ridgeHalfLen,
          // Back hip
          +eW, wallH,          -eD,
          -eW, wallH,          -eD,
          0,   wallH + ridgeH, -ridgeHalfLen,
          // Left slope
          -eW, wallH,          -eD,
          -eW, wallH,          +eD,
          0,   wallH + ridgeH, +ridgeHalfLen,
          0,   wallH + ridgeH, -ridgeHalfLen,
          // Right slope
          +eW, wallH,          +eD,
          +eW, wallH,          -eD,
          0,   wallH + ridgeH, -ridgeHalfLen,
          0,   wallH + ridgeH, +ridgeHalfLen,
        ]);
        const idx = new Uint16Array([
          0, 1, 2,
          3, 4, 5,
          6, 7, 8,  6, 8, 9,
          10, 11, 12, 10, 12, 13,
        ]);
        const g = new THREE.BufferGeometry();
        g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
        g.setIndex(new THREE.BufferAttribute(idx, 1));
        g.computeVertexNormals();
        return (
          <group position={[offsetX, 0, offsetZ]}>
            <mesh geometry={g} castShadow>{mat}</mesh>
          </group>
        );
      }
    }

    default: { // gabled
      // eW = eave extent along ridge axis (gable overhang)
      // eD = eave extent perpendicular to ridge (eave overhang)
      if (isLongitudinal) {
        // Ridge along X-axis; eaves at Z=±halfD, gable ends at X=±halfW
        const eW = halfW + oh; // gable end extends
        const eD = halfD + oh; // eave extends
        const verts = new Float32Array([
          // Front slope (quad, eave at Z=+eD)
          -eW, wallH,          +eD,
          +eW, wallH,          +eD,
          +eW, wallH + ridgeH, 0,
          -eW, wallH + ridgeH, 0,
          // Back slope (quad, eave at Z=-eD)
          +eW, wallH,          -eD,
          -eW, wallH,          -eD,
          -eW, wallH + ridgeH, 0,
          +eW, wallH + ridgeH, 0,
          // Left gable (triangle at X=-eW)
          -eW, wallH,          -eD,
          -eW, wallH,          +eD,
          -eW, wallH + ridgeH, 0,
          // Right gable (triangle at X=+eW)
          +eW, wallH,          +eD,
          +eW, wallH,          -eD,
          +eW, wallH + ridgeH, 0,
        ]);
        const idx = new Uint16Array([
          0, 1, 2,  0, 2, 3,
          4, 5, 6,  4, 6, 7,
          8, 9, 10,
          11, 12, 13,
        ]);
        const g = new THREE.BufferGeometry();
        g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
        g.setIndex(new THREE.BufferAttribute(idx, 1));
        g.computeVertexNormals();
        return (
          <group position={[offsetX, 0, offsetZ]}>
            <mesh geometry={g} castShadow>{mat}</mesh>
          </group>
        );
      } else {
        // Transverse: ridge along Z-axis; eaves at X=±halfW, gable ends at Z=±halfD
        const eW = halfW + oh; // eave extends
        const eD = halfD + oh; // gable end extends
        const verts = new Float32Array([
          // Left slope (quad, eave at X=-eW)
          0,    wallH + ridgeH, -eD,
          0,    wallH + ridgeH, +eD,
          -eW,  wallH,          +eD,
          -eW,  wallH,          -eD,
          // Right slope (quad, eave at X=+eW)
          0,    wallH + ridgeH, +eD,
          0,    wallH + ridgeH, -eD,
          +eW,  wallH,          -eD,
          +eW,  wallH,          +eD,
          // Front gable (triangle at Z=+eD)
          -eW,  wallH,          +eD,
          +eW,  wallH,          +eD,
          0,    wallH + ridgeH, +eD,
          // Back gable (triangle at Z=-eD)
          +eW,  wallH,          -eD,
          -eW,  wallH,          -eD,
          0,    wallH + ridgeH, -eD,
        ]);
        const idx = new Uint16Array([
          0, 1, 2,  0, 2, 3,
          4, 5, 6,  4, 6, 7,
          8, 9, 10,
          11, 12, 13,
        ]);
        const g = new THREE.BufferGeometry();
        g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
        g.setIndex(new THREE.BufferAttribute(idx, 1));
        g.computeVertexNormals();
        return (
          <group position={[offsetX, 0, offsetZ]}>
            <mesh geometry={g} castShadow>{mat}</mesh>
          </group>
        );
      }
    }
  }
}

function Roof({ geometry }: { geometry: HouseGeometry3D }) {
  const { building, roof, materials } = geometry;
  const wallH = building.floors * building.floorHeightM + building.basementM;
  return (
    <RoofMesh
      W={building.widthM}
      D={building.depthM}
      wallH={wallH}
      roof={roof}
      roofColor={materials.roofColor}
      footprint={building.footprint}
    />
  );
}

// ─── Facade windows ───────────────────────────────────────────────────────────

/** Derive window frame colour: warm wood for vertical-clad buildings, trim otherwise */
function resolveFrameColor(facadeMaterial: string | undefined, trimColor: string): string {
  return facadeMaterial === "vertical_cladding" ? "#c8a96e" : trimColor;
}

interface FacadeWindowsProps {
  geometry: HouseGeometry3D;
  facadeKey: string;
}

function FacadeWindowsMesh({ geometry, facadeKey }: FacadeWindowsProps) {
  const { building, materials, facades } = geometry;
  const windows = facades[facadeKey];
  if (!windows || windows.length === 0) return null;

  const W = building.widthM;
  const D = building.depthM;
  const fH = building.floorHeightM;
  const bH = building.basementM;
  const wd = 0.09;
  const frameColor = resolveFrameColor(materials.facadeMaterial, materials.trimColor);

  return (
    <>
      {windows.map((win, i) => {
        const winH = win.heightRel * fH;
        const winY = bH + (win.yFloor - 1) * fH + fH * 0.4;

        let px = 0, py = winY, pz = 0;
        let rotY = 0;
        let spanW = 0;

        switch (facadeKey) {
          case "front":
            px = (win.xRel - 0.5) * W;
            pz = D / 2 + wd / 2;
            spanW = win.widthRel * W;
            break;
          case "back":
            px = (0.5 - win.xRel) * W;
            pz = -(D / 2 + wd / 2);
            spanW = win.widthRel * W;
            break;
          case "left":
            px = -(W / 2 + wd / 2);
            pz = (win.xRel - 0.5) * D;
            rotY = Math.PI / 2;
            spanW = win.widthRel * D;
            break;
          case "right":
            px = W / 2 + wd / 2;
            pz = (0.5 - win.xRel) * D;
            rotY = Math.PI / 2;
            spanW = win.widthRel * D;
            break;
          default:
            return null;
        }

        return (
          <group key={`${facadeKey}-w${i}`} position={[px, py, pz]} rotation={[0, rotY, 0]}>
            <WindowGroup spanW={spanW} winH={winH} frameColor={frameColor} />
          </group>
        );
      })}
    </>
  );
}

// ─── Secondary volume components ──────────────────────────────────────────────
interface VolumeProps {
  vol: Volume3D;
  materials: HouseGeometry3D["materials"];
  basementM: number;
}

function VolumeBody({ vol, materials, basementM }: VolumeProps) {
  const H = vol.floors * vol.floorHeightM;
  return (
    <mesh position={[vol.offsetX, basementM + H / 2, vol.offsetZ]} castShadow receiveShadow>
      <boxGeometry args={[vol.widthM, H, vol.depthM]} />
      <FacadeBodyMat
        color={materials.facadeColor}
        facadeMaterial={materials.facadeMaterial}
        trimColor={materials.trimColor}
        W={vol.widthM}
        H={H}
      />
    </mesh>
  );
}

function VolumeRoof({ vol, materials, basementM }: VolumeProps) {
  const wallH = vol.floors * vol.floorHeightM + basementM;
  return (
    <RoofMesh
      W={vol.widthM}
      D={vol.depthM}
      wallH={wallH}
      roof={vol.roof}
      roofColor={materials.roofColor}
      offsetX={vol.offsetX}
      offsetZ={vol.offsetZ}
    />
  );
}

function VolumeWindows({ vol, materials, basementM }: VolumeProps) {
  const fH = vol.floorHeightM;
  const wd = 0.09;
  const frameColor = resolveFrameColor(materials.facadeMaterial, materials.trimColor);
  const results: ReactElement[] = [];

  for (const facadeKey of ["front", "back", "left", "right"] as const) {
    const windows = vol.facades[facadeKey];
    if (!windows || windows.length === 0) continue;

    windows.forEach((win, i) => {
      const winH = win.heightRel * fH;
      const winY = basementM + (win.yFloor - 1) * fH + fH * 0.4;

      let px = vol.offsetX;
      let pz = vol.offsetZ;
      let rotY = 0;
      let spanW = 0;

      switch (facadeKey) {
        case "front":
          px = vol.offsetX + (win.xRel - 0.5) * vol.widthM;
          pz = vol.offsetZ + vol.depthM / 2 + wd / 2;
          spanW = win.widthRel * vol.widthM;
          break;
        case "back":
          px = vol.offsetX + (0.5 - win.xRel) * vol.widthM;
          pz = vol.offsetZ - vol.depthM / 2 - wd / 2;
          spanW = win.widthRel * vol.widthM;
          break;
        case "left":
          px = vol.offsetX - vol.widthM / 2 - wd / 2;
          pz = vol.offsetZ + (win.xRel - 0.5) * vol.depthM;
          rotY = Math.PI / 2;
          spanW = win.widthRel * vol.depthM;
          break;
        case "right":
          px = vol.offsetX + vol.widthM / 2 + wd / 2;
          pz = vol.offsetZ + (0.5 - win.xRel) * vol.depthM;
          rotY = Math.PI / 2;
          spanW = win.widthRel * vol.depthM;
          break;
      }

      results.push(
        <group key={`${vol.id}-${facadeKey}-w${i}`} position={[px, winY, pz]} rotation={[0, rotY, 0]}>
          <WindowGroup spanW={spanW} winH={winH} frameColor={frameColor} />
        </group>
      );
    });
  }

  return <>{results}</>;
}

// ─── Ground ───────────────────────────────────────────────────────────────────
function Ground() {
  return (
    <mesh rotation={[-Math.PI / 2, 0, 0]} position={[0, 0, 0]} receiveShadow>
      <planeGeometry args={[120, 120]} />
      <meshPhysicalMaterial color="#4a7c3f" roughness={1.0} metalness={0.0} envMapIntensity={0.1} />
    </mesh>
  );
}

// ─── Door ─────────────────────────────────────────────────────────────────────
function DoorMesh({ door, geometry }: { door: Door3D; geometry: HouseGeometry3D }) {
  const { building, materials } = geometry;
  const W = building.widthM;
  const D = building.depthM;
  const bH = building.basementM ?? 0;
  const wd = 0.12;
  const ft = 0.06;
  const dW = door.widthM;
  const dH = door.heightM;
  const centerY = bH + dH / 2;

  const frameColor = resolveFrameColor(materials.facadeMaterial, materials.trimColor);

  let px = 0, pz = 0, rotY = 0;
  switch (door.wall) {
    case "back":  px = (0.5 - door.xRel) * W; pz = -(D / 2 + wd / 2); break;
    case "left":  px = -(W / 2 + wd / 2); pz = (door.xRel - 0.5) * D; rotY = Math.PI / 2; break;
    case "right": px =  W / 2 + wd / 2;   pz = (0.5 - door.xRel) * D; rotY = Math.PI / 2; break;
    default:      px = (door.xRel - 0.5) * W; pz = D / 2 + wd / 2; break;
  }

  return (
    <group position={[px, centerY, pz]} rotation={[0, rotY, 0]}>
      {/* Top header */}
      <mesh position={[0, dH / 2 + ft / 2, 0]} castShadow>
        <boxGeometry args={[dW + ft * 2, ft, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      {/* Left jamb */}
      <mesh position={[-(dW / 2 + ft / 2), 0, 0]} castShadow>
        <boxGeometry args={[ft, dH, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      {/* Right jamb */}
      <mesh position={[dW / 2 + ft / 2, 0, 0]} castShadow>
        <boxGeometry args={[ft, dH, wd]} />
        <TrimMat color={frameColor} />
      </mesh>
      {/* Door panel */}
      <mesh position={[0, 0, -0.02]} castShadow>
        <boxGeometry args={[dW - ft * 0.5, dH - ft * 0.5, 0.06]} />
        <meshStandardMaterial color={hex(frameColor)} roughness={0.35} metalness={0.05} />
      </mesh>
    </group>
  );
}

// ─── Patio / terrace slab ─────────────────────────────────────────────────────
function PatioMesh({ patio, geometry }: { patio: Patio3D; geometry: HouseGeometry3D }) {
  const { building } = geometry;
  const W = building.widthM;
  const D = building.depthM;
  const thickness = 0.14;
  const halfT = thickness / 2;

  let pw = patio.widthM, pd = patio.depthM, px = 0, pz = 0;
  switch (patio.wall) {
    case "back":  pz = -(D / 2 + pd / 2); break;
    case "left":  px = -(W / 2 + pd / 2); [pw, pd] = [pd, pw]; break;
    case "right": px =  (W / 2 + pd / 2); [pw, pd] = [pd, pw]; break;
    default:      pz =  (D / 2 + pd / 2); break;
  }

  return (
    <mesh position={[px, halfT, pz]} receiveShadow castShadow>
      <boxGeometry args={[pw, thickness, pd]} />
      <meshStandardMaterial color="#b0a080" roughness={0.9} metalness={0.0} />
    </mesh>
  );
}

// ─── House scene ──────────────────────────────────────────────────────────────
function HouseScene({ geometry }: { geometry: HouseGeometry3D }) {
  const volumes = geometry.volumes ?? [];
  const { building } = geometry;

  return (
    <>
      {/* Sky backdrop */}
      <Sky
        sunPosition={SUN}
        turbidity={5}
        rayleigh={1.2}
        mieCoefficient={0.004}
        mieDirectionalG={0.85}
      />

      {/* Lighting */}
      <ambientLight intensity={0.6} />
      <hemisphereLight color="#c8dae8" groundColor="#7a6850" intensity={0.35} />

      {/* Primary sun — upper-right-back, casts shadows on front-left face */}
      <directionalLight
        position={SUN}
        intensity={2.2}
        castShadow
        shadow-mapSize-width={2048}
        shadow-mapSize-height={2048}
        shadow-camera-far={80}
        shadow-camera-left={-30}
        shadow-camera-right={30}
        shadow-camera-top={30}
        shadow-camera-bottom={-30}
        shadow-bias={-0.0003}
      />

      {/* Soft fill from front-left to brighten the camera-facing faces */}
      <directionalLight position={[-8, 10, 12]} intensity={0.5} />

      {/* House geometry */}
      <Ground />
      <Foundation geometry={geometry} />
      <BuildingBody geometry={geometry} />
      <FloorBands geometry={geometry} />
      <Roof geometry={geometry} />

      {/* Windows on all four main-building facades */}
      {["front", "back", "left", "right"].map((f) => (
        <FacadeWindowsMesh key={f} geometry={geometry} facadeKey={f} />
      ))}

      {geometry.door && <DoorMesh door={geometry.door} geometry={geometry} />}
      {geometry.patio && <PatioMesh patio={geometry.patio} geometry={geometry} />}

      {/* Secondary volumes (wings / annexes) */}
      {volumes.map((vol) => (
        <group key={vol.id}>
          <VolumeBody vol={vol} materials={geometry.materials} basementM={building.basementM} />
          <VolumeRoof vol={vol} materials={geometry.materials} basementM={building.basementM} />
          <VolumeWindows vol={vol} materials={geometry.materials} basementM={building.basementM} />
        </group>
      ))}
    </>
  );
}

// ─── Public component ─────────────────────────────────────────────────────────
interface House3DViewerProps {
  geometry: HouseGeometry3D;
  heightPx?: number;
}

export default function House3DViewer({ geometry, heightPx = 500 }: House3DViewerProps) {
  const { building } = geometry;
  const volumes = geometry.volumes ?? [];

  const maxExtentX = Math.max(
    building.widthM / 2,
    ...volumes.map((v) => Math.abs(v.offsetX) + v.widthM / 2),
  );
  const maxExtentZ = Math.max(
    building.depthM / 2,
    ...volumes.map((v) => Math.abs(v.offsetZ) + v.depthM / 2),
  );
  const maxDim = Math.max(maxExtentX, maxExtentZ) * 2;
  const camDist = maxDim * 1.8 + 8;
  const wallH = building.floors * building.floorHeightM + building.basementM;

  // Camera at front-left 45° angle: negative X (left), positive Z (front-side)
  const camX = -camDist * 0.65;
  const camY = wallH * 1.2 + 5;
  const camZ = camDist * 0.85;

  return (
    <div
      style={{ height: heightPx }}
      className="w-full overflow-hidden rounded-xl border border-white/[0.07] bg-slate-950"
    >
      <Canvas
        shadows
        camera={{
          position: [camX, camY, camZ],
          fov: 40,
          near: 0.1,
          far: 1000,
        }}
        gl={{ antialias: true }}
      >
        <Suspense fallback={null}>
          <HouseScene geometry={geometry} />
          <OrbitControls
            enableDamping
            dampingFactor={0.06}
            minDistance={4}
            maxDistance={100}
            maxPolarAngle={Math.PI / 2 - 0.02}
            target={[0, wallH / 2, 0]}
          />
        </Suspense>
      </Canvas>
    </div>
  );
}
