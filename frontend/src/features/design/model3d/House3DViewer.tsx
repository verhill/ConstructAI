// frontend/src/features/design/model3d/House3DViewer.tsx
//
// R3F-shell runt SceneBuilder. All renderingslogik (geometri, material,
// belysning, omgivning) är deterministisk och bor i src/three/.
//
// HDRI/Sky-hantering ligger HÄR via drei `<Sky>` (+ optional `<Environment>`)
// — det är suspense-säkert och kraschar inte vid saknad fil. Reflektioner i
// glas drivs av RoomEnvironment som LightingRig sätter via scene.environment.

import { Suspense, useEffect, useMemo, useRef } from "react";
import { Canvas, useThree } from "@react-three/fiber";
import { OrbitControls, Sky, Environment } from "@react-three/drei";
import * as THREE from "three";
import type { HouseGeometry3D } from "../../../shared/contracts/houseGeometry";
import { SceneBuilder } from "../../../three/SceneBuilder";

interface HouseSceneRootProps {
  geometry: HouseGeometry3D;
  onBuilt?: (info: { bbox: THREE.Box3; wallHeight: number }) => void;
}

function disposeGroup(root: THREE.Object3D): void {
  root.traverse((obj) => {
    if ((obj as THREE.Mesh).isMesh) {
      const mesh = obj as THREE.Mesh;
      mesh.geometry?.dispose();
      const mat = mesh.material;
      if (Array.isArray(mat)) {
        mat.forEach(m => m.dispose());
      } else if (mat) {
        mat.dispose();
      }
    }
  });
}

function HouseSceneRoot({ geometry, onBuilt }: HouseSceneRootProps) {
  const { scene, gl } = useThree();
  const lightingRef = useRef<{ dispose: () => void } | null>(null);

  const built = useMemo(() => {
    const builder = new SceneBuilder();
    return builder.build(geometry);
  }, [geometry]);

  useEffect(() => {
    lightingRef.current?.dispose();
    const builder = new SceneBuilder();
    lightingRef.current = builder.applyEnvironment(scene, gl, built.buildingBBox);
    onBuilt?.({ bbox: built.buildingBBox, wallHeight: built.wallHeight });

    return () => {
      lightingRef.current?.dispose();
      lightingRef.current = null;
    };
  }, [built, scene, gl, onBuilt]);

  useEffect(() => {
    const g = built.group;
    return () => disposeGroup(g);
  }, [built.group]);

  return <primitive object={built.group} />;
}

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
  const wallH = building.floors * building.floorHeightM;

  // Fotografisk arkitekturvinkel — låg kamera från hushornet
  const camDist = maxDim * 1.75 + 8;
  // Vänster framhörn — samma komposition som Imagen-konceptbilderna
  // (synlig sidovägg till vänster om fronten, L-formens steg läsbart).
  // Bildens sidodata mappas till vänsterväggen vid parsegränsen i backend.
  const camX = -camDist * 0.6;
  const camY = wallH * 0.5 + 3;  // lite över mitten
  const camZ = camDist * 0.9;    // från framsidan

  console.log(`[pt6] camera x=${camX.toFixed(1)} y=${camY.toFixed(1)} z=${camZ.toFixed(1)} → standardvyn visar front(+Z) + ${camX < 0 ? "VÄNSTER(-X)" : "HÖGER(+X)"} vägg`);

  return (
    <div
      style={{ height: heightPx }}
      className="w-full overflow-hidden rounded-xl border border-white/[0.07] bg-slate-950"
    >
      <Canvas
        shadows
        camera={{ position: [camX, camY, camZ], fov: 40, near: 0.1, far: 1000 }}
        gl={{ antialias: true, powerPreference: "high-performance" }}
      >
        <Suspense fallback={null}>
          {/* HDRI driver scene.environment (reflektioner i glas + metall).
              Skriver över RoomEnvironment som LightingRig sätter som fallback
              tills .hdr laddats. Ingen `background`-prop → HDRI är osynlig,
              Sky-gradienten nedan är det användaren ser. */}
          <Environment files="/hdri/env.hdr" background={false} environmentIntensity={1.2} />
          {/* Synlig bakgrundsgradient. distance/sun-parametrar matchar
              LightingRig:s sun-position [15,20,10] så solreflex i fönster
              ligger där skuggan sätter solen. */}
          <Sky
            distance={450000}
            sunPosition={[-2, 0.2, 1]}
            inclination={0.505}
            azimuth={0.3}
            turbidity={6}
            rayleigh={1.5}
            mieCoefficient={0.005}
            mieDirectionalG={0.85}
          />
          <HouseSceneRoot geometry={geometry} />
          <OrbitControls
            enableDamping
            dampingFactor={0.06}
            minDistance={4}
            maxDistance={100}
            maxPolarAngle={Math.PI / 2 - 0.02}
            target={[0, wallH * 0.4, 0]}
          />
        </Suspense>
      </Canvas>
    </div>
  );
}
