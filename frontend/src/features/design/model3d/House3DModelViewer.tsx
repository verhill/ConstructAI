import { Suspense, lazy, useMemo } from "react";
import { Canvas } from "@react-three/fiber";
import { OrbitControls, Sky } from "@react-three/drei";
import * as THREE from "three";
import type { HouseGeometry3D } from "../../../shared/contracts/houseGeometry";

// Lazy-load the SceneBuilder-based viewer to avoid blocking the bundle
const House3DViewer = lazy(() => import("./House3DViewer"));

// ─── Types (mirror C# House3DModel — camelCase via JsonNamingPolicy.CamelCase) ─
interface GeometryParams {
  width?: number;
  height?: number;
  depth?: number;
  ridgeHeight?: number;
  ridgeAxis?: "x" | "z";
  overhang?: number;
}

interface MeshSpec {
  name: string;
  geometry: { type: string; params?: GeometryParams };
  material: {
    color: string;
    roughness: number;
    metalness: number;
    transparent?: boolean;
    opacity?: number;
  };
  position: [number, number, number];
  rotation: [number, number, number];
  castShadow: boolean;
  receiveShadow: boolean;
}

export interface House3DModel {
  sceneSetup: {
    backgroundColor: string;
    cameraPosition: [number, number, number];
    cameraTarget: [number, number, number];
  };
  lights: {
    type: string;
    color: string;
    intensity: number;
    position: [number, number, number];
    castShadow: boolean;
  }[];
  meshes: MeshSpec[];
  completeThreejsCode: string;
  modelHash: string;
}

// ─── Sun direction ────────────────────────────────────────────────────────────
const SUN: [number, number, number] = [15, 20, 10];

function hex(color: string): THREE.Color {
  try { return new THREE.Color(color); }
  catch { return new THREE.Color("#cccccc"); }
}

// ─── buildFullGableRoof ───────────────────────────────────────────────────────
// Two slopes + two vertical gable end triangles. Local Y=0 at eave, Y=rh at ridge.
//
// ridgeAxis='x':  ridge from (-hw, rh, 0) → (+hw, rh, 0); eaves at Z=±hd; gables at X=±hw.
// ridgeAxis='z':  ridge from (0, rh, -hd) → (0, rh, +hd); eaves at X=±hw; gables at Z=±hd.
//
// Vertex layout (both axes share the same corner indices):
//   v0=(-hw,0,-hd)  v1=(+hw,0,-hd)  v2=(+hw,0,+hd)  v3=(-hw,0,+hd)
//   v4 = ridge end A,  v5 = ridge end B
function buildFullGableRoof(params: {
  width: number;
  depth: number;
  ridgeHeight: number;
  ridgeAxis: "x" | "z";
  overhang?: number;
}): THREE.BufferGeometry {
  const OV = params.overhang ?? 0.5;
  const rh = params.ridgeHeight > 0.05 ? params.ridgeHeight : params.width * 0.35;
  const hw = params.width  / 2 + OV;
  const hd = params.depth  / 2 + OV;

  let verts: Float32Array;
  let idx: Uint16Array;

  if (params.ridgeAxis === "x") {
    // v4 = left ridge end (-hw, rh, 0), v5 = right ridge end (+hw, rh, 0)
    verts = new Float32Array([
      -hw, 0,  -hd,   // v0 back-left
       hw, 0,  -hd,   // v1 back-right
       hw, 0,   hd,   // v2 front-right
      -hw, 0,   hd,   // v3 front-left
      -hw, rh,   0,   // v4 left ridge end
       hw, rh,   0,   // v5 right ridge end
    ]);
    idx = new Uint16Array([
      0, 1, 5,  0, 5, 4,   // back slope
      3, 4, 5,  3, 5, 2,   // front slope
      0, 4, 3,             // left gable
      1, 2, 5,             // right gable
    ]);
  } else {
    // ridgeAxis === "z": v4 = back ridge (0, rh, -hd), v5 = front ridge (0, rh, +hd)
    verts = new Float32Array([
      -hw, 0,  -hd,   // v0 back-left
       hw, 0,  -hd,   // v1 back-right
       hw, 0,   hd,   // v2 front-right
      -hw, 0,   hd,   // v3 front-left
        0, rh, -hd,   // v4 back ridge end
        0, rh,  hd,   // v5 front ridge end
    ]);
    idx = new Uint16Array([
      0, 3, 5,  0, 5, 4,   // left slope
      1, 4, 5,  1, 5, 2,   // right slope
      0, 4, 1,             // back gable
      3, 5, 2,             // front gable
    ]);
  }

  const g = new THREE.BufferGeometry();
  g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  g.computeVertexNormals();
  return g;
}

// ─── buildClippedGableRoof ────────────────────────────────────────────────────
// Gable roof with per-side overhang control. Useful for secondary volumes
// (e.g. an L-shape wing whose back face meets the main body: set backOverhang=0).
// Ridge axis convention is identical to buildFullGableRoof.
function buildClippedGableRoof(params: {
  width: number;
  depth: number;
  ridgeHeight: number;
  ridgeAxis: "x" | "z";
  overhang?: number;
  backOverhang?: number;  // overhang on the back face (Z=-hd / X=-hw side); defaults to overhang
}): THREE.BufferGeometry {
  const OV      = params.overhang ?? 0.5;
  const backOV  = params.backOverhang ?? OV;
  const rh = params.ridgeHeight > 0.05 ? params.ridgeHeight : params.width * 0.35;
  const hw = params.width / 2 + OV;
  const hd = params.depth / 2;

  let verts: Float32Array;
  let idx: Uint16Array;

  if (params.ridgeAxis === "x") {
    // back face at Z=-(hd+backOV), front face at Z=+(hd+OV)
    const zBack  = -(hd + backOV);
    const zFront =   hd + OV;
    verts = new Float32Array([
      -hw, 0, zBack,   // v0 back-left
       hw, 0, zBack,   // v1 back-right
       hw, 0, zFront,  // v2 front-right
      -hw, 0, zFront,  // v3 front-left
      -hw, rh, 0,      // v4 left ridge end
       hw, rh, 0,      // v5 right ridge end
    ]);
    idx = new Uint16Array([
      0, 1, 5,  0, 5, 4,   // back slope
      3, 4, 5,  3, 5, 2,   // front slope
      0, 4, 3,             // left gable
      1, 2, 5,             // right gable
    ]);
  } else {
    // ridgeAxis === "z": back face at Z=-(hd+backOV), front face at Z=+(hd+OV)
    const zBack  = -(hd + backOV);
    const zFront =   hd + OV;
    verts = new Float32Array([
      -hw, 0, zBack,    // v0 back-left
       hw, 0, zBack,    // v1 back-right
       hw, 0, zFront,   // v2 front-right
      -hw, 0, zFront,   // v3 front-left
        0, rh, zBack,   // v4 back ridge end
        0, rh, zFront,  // v5 front ridge end
    ]);
    idx = new Uint16Array([
      0, 3, 5,  0, 5, 4,   // left slope
      1, 4, 5,  1, 5, 2,   // right slope
      0, 4, 1,             // back gable
      3, 5, 2,             // front gable
    ]);
  }

  const g = new THREE.BufferGeometry();
  g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  g.computeVertexNormals();
  return g;
}

// ─── buildShedRoof ────────────────────────────────────────────────────────────
// Single-slope plane. Front eave (Z=+hd) is low (Y=0), back eave (Z=-hd) is high (Y=rh).
function buildShedRoof(params: {
  width: number;
  depth: number;
  ridgeHeight: number;
  overhang?: number;
}): THREE.BufferGeometry {
  const OV = params.overhang ?? 0.5;
  const hw = params.width / 2 + OV;
  const hd = params.depth / 2 + OV;
  const rh = params.ridgeHeight;

  const verts = new Float32Array([
    -hw,  0,  hd,   // v0 front-left  (low)
     hw,  0,  hd,   // v1 front-right (low)
     hw, rh, -hd,   // v2 back-right  (high)
    -hw, rh, -hd,   // v3 back-left   (high)
  ]);
  const idx = new Uint16Array([0, 1, 2,  0, 2, 3]);

  const g = new THREE.BufferGeometry();
  g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  g.computeVertexNormals();
  return g;
}

// ─── buildHipRoof ─────────────────────────────────────────────────────────────
// Four trapezoidal hip slopes meeting at a central ridge segment.
function buildHipRoof(params: {
  width: number;
  depth: number;
  ridgeHeight: number;
  ridgeAxis?: "x" | "z";
  overhang?: number;
}): THREE.BufferGeometry {
  const OV = params.overhang ?? 0.5;
  const rh = params.ridgeHeight > 0.05 ? params.ridgeHeight : params.width * 0.3;
  const hw = params.width  / 2 + OV;
  const hd = params.depth  / 2 + OV;
  const isLong = (params.ridgeAxis ?? "x") === "x";

  let verts: Float32Array;
  let idx: Uint16Array;

  if (isLong) {
    // Ridge along X; hip ends at X=±ridgeLen
    const ridgeLen = Math.max(params.width * 0.25, hw - hd);
    verts = new Float32Array([
      -hw, 0, -hd,            // v0 back-left
       hw, 0, -hd,            // v1 back-right
       hw, 0,  hd,            // v2 front-right
      -hw, 0,  hd,            // v3 front-left
      -ridgeLen, rh, 0,       // v4 left ridge end
       ridgeLen, rh, 0,       // v5 right ridge end
    ]);
    idx = new Uint16Array([
      0, 1, 5,  0, 5, 4,   // back slope (trapezoid)
      3, 4, 5,  3, 5, 2,   // front slope (trapezoid)
      0, 4, 3,             // left hip (triangle)
      1, 2, 5,             // right hip (triangle)
    ]);
  } else {
    // Ridge along Z; hip ends at Z=±ridgeLen
    const ridgeLen = Math.max(params.depth * 0.25, hd - hw);
    verts = new Float32Array([
      -hw, 0, -hd,            // v0 back-left
       hw, 0, -hd,            // v1 back-right
       hw, 0,  hd,            // v2 front-right
      -hw, 0,  hd,            // v3 front-left
        0, rh, -ridgeLen,     // v4 back ridge end
        0, rh,  ridgeLen,     // v5 front ridge end
    ]);
    idx = new Uint16Array([
      0, 3, 5,  0, 5, 4,   // left slope (trapezoid)
      1, 4, 5,  1, 5, 2,   // right slope (trapezoid)
      0, 4, 1,             // back hip (triangle)
      3, 5, 2,             // front hip (triangle)
    ]);
  }

  const g = new THREE.BufferGeometry();
  g.setAttribute("position", new THREE.BufferAttribute(verts, 3));
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  g.computeVertexNormals();
  return g;
}

// ─── buildGeometry ────────────────────────────────────────────────────────────
// Dispatches to the appropriate builder based on MeshSpec geometry type.
function buildGeometry(spec: MeshSpec): THREE.BufferGeometry {
  const p    = spec.geometry.params;
  const w    = p?.width        ?? 1;
  const h    = p?.height       ?? 1;
  const d    = p?.depth        ?? 1;
  const rh   = p?.ridgeHeight  ?? w * 0.35;
  const axis = (p?.ridgeAxis   ?? "x") as "x" | "z";
  const ov   = p?.overhang     ?? 0.5;

  switch (spec.geometry.type) {
    case "GableRoof":
      return buildFullGableRoof({ width: w, depth: d, ridgeHeight: rh, ridgeAxis: axis, overhang: ov });
    case "ClippedGableRoof":
      return buildClippedGableRoof({ width: w, depth: d, ridgeHeight: rh, ridgeAxis: axis, overhang: ov });
    case "ShedRoof":
      return buildShedRoof({ width: w, depth: d, ridgeHeight: rh, overhang: ov });
    case "HipRoof":
      return buildHipRoof({ width: w, depth: d, ridgeHeight: rh, ridgeAxis: axis, overhang: ov });
    case "BoxGeometry":
    default:
      return new THREE.BoxGeometry(w, h, d);
  }
}

// ─── snapWindowToWall ─────────────────────────────────────────────────────────
// Nudges a window mesh 0.01 units outward from the building face to prevent z-fighting.
// Determines the dominant face axis from the position's X vs Z magnitude.
function snapWindowToWall(
  pos: [number, number, number],
): [number, number, number] {
  const INSET = 0.01;
  if (Math.abs(pos[0]) >= Math.abs(pos[2])) {
    return [pos[0] > 0 ? pos[0] + INSET : pos[0] - INSET, pos[1], pos[2]];
  } else {
    return [pos[0], pos[1], pos[2] > 0 ? pos[2] + INSET : pos[2] - INSET];
  }
}

// ─── Single mesh ──────────────────────────────────────────────────────────────
function SceneMesh({ spec }: { spec: MeshSpec }) {
  const isRoof    = spec.name.startsWith("roof_");
  const isWindow  = spec.name.startsWith("window_");
  const isGlass   = spec.material.transparent === true;

  // eslint-disable-next-line react-hooks/exhaustive-deps
  const geom = useMemo(() => buildGeometry(spec), [spec.name, spec.geometry.type,
    spec.geometry.params?.width, spec.geometry.params?.depth,
    spec.geometry.params?.height, spec.geometry.params?.ridgeHeight,
    spec.geometry.params?.ridgeAxis, spec.geometry.params?.overhang]);

  const pos: [number, number, number] = isWindow
    ? snapWindowToWall(spec.position)
    : spec.position;

  return (
    <mesh
      geometry={geom}
      position={pos}
      rotation={spec.rotation}
      castShadow={spec.castShadow}
      receiveShadow={spec.receiveShadow}
    >
      {isRoof ? (
        <meshStandardMaterial
          color={hex(spec.material.color)}
          roughness={spec.material.roughness}
          metalness={spec.material.metalness}
          side={THREE.DoubleSide}
        />
      ) : isGlass ? (
        <meshStandardMaterial
          color={hex(spec.material.color)}
          roughness={spec.material.roughness}
          metalness={spec.material.metalness}
          transparent
          opacity={spec.material.opacity ?? 0.6}
        />
      ) : (
        <meshStandardMaterial
          color={hex(spec.material.color)}
          roughness={spec.material.roughness}
          metalness={spec.material.metalness}
        />
      )}
    </mesh>
  );
}

// ─── Scene ────────────────────────────────────────────────────────────────────
function House3DModelScene({ model }: { model: House3DModel }) {
  return (
    <>
      <Sky
        sunPosition={SUN}
        turbidity={5}
        rayleigh={1.2}
        mieCoefficient={0.004}
        mieDirectionalG={0.85}
      />
      <ambientLight intensity={0.6} />
      <hemisphereLight color="#c8dae8" groundColor="#7a6850" intensity={0.35} />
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
      <directionalLight position={[-8, 10, 12]} intensity={0.5} />

      {/* Ground */}
      <mesh rotation={[-Math.PI / 2, 0, 0]} position={[0, -0.31, 0]} receiveShadow>
        <planeGeometry args={[120, 120]} />
        <meshPhysicalMaterial color="#4a7c3f" roughness={1.0} metalness={0.0} envMapIntensity={0.1} />
      </mesh>

      {model.meshes.map((spec) => (
        <SceneMesh key={spec.name} spec={spec} />
      ))}
    </>
  );
}

// ─── Combined response type from POST /api/house3d/generate ─────────────────
export interface House3DGeneratedResponse {
  model: House3DModel;
  /** Present in new pipeline responses — preferred for SceneBuilder/House3DViewer rendering. */
  geometry?: HouseGeometry3D;
}

// ─── Public component ─────────────────────────────────────────────────────────
interface House3DModelViewerProps {
  /** Accept either the combined pipeline response or just the raw House3DModel. */
  response: House3DGeneratedResponse;
  heightPx?: number;
}

export default function House3DModelViewer({ response, heightPx = 500 }: House3DModelViewerProps) {
  // Prefer SceneBuilder / House3DViewer when geometry spec is available.
  // This gives PBR textures, CSG window holes, and lighting rig — same quality as the legacy pipeline.
  if (response.geometry) {
    return (
      <Suspense fallback={
        <div style={{ height: heightPx }} className="w-full overflow-hidden rounded-xl border border-white/[0.07] bg-slate-950" />
      }>
        <House3DViewer geometry={response.geometry} heightPx={heightPx} />
      </Suspense>
    );
  }

  // Fallback: raw mesh rendering when no geometry spec is present
  const { model } = response;
  const cam = model.sceneSetup.cameraPosition;
  const tgt = model.sceneSetup.cameraTarget;

  return (
    <div
      style={{ height: heightPx }}
      className="w-full overflow-hidden rounded-xl border border-white/[0.07] bg-slate-950"
    >
      <Canvas
        shadows
        camera={{ position: cam, fov: 40, near: 0.1, far: 1000 }}
        gl={{ antialias: true }}
      >
        <Suspense fallback={null}>
          <House3DModelScene model={model} />
          <OrbitControls
            enableDamping
            dampingFactor={0.06}
            minDistance={4}
            maxDistance={100}
            maxPolarAngle={Math.PI / 2 - 0.02}
            target={tgt}
          />
        </Suspense>
      </Canvas>
    </div>
  );
}
