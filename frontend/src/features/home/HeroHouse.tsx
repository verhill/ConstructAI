// constructai/src/components/home/HeroHouse.tsx
//
// Startsidans hjälte: en levande, långsamt roterande 3D-modell renderad av
// projektets egen deterministiska SceneBuilder. Inga delade komponenter ändras
// — vi återanvänder själva motorn (SceneBuilder) och monteringsmönstret från
// House3DViewer, men med egen canvas-styling och autorotation.
//
// Lazy-laddas av HomePage så att Three.js-buntet inte blockerar första paint.

import { Suspense, useEffect, useMemo, useRef } from "react";
import { Canvas, useThree } from "@react-three/fiber";
import { OrbitControls, Sky, Environment } from "@react-three/drei";
import * as THREE from "three";
import { useReducedMotion } from "framer-motion";
import type { HouseGeometry3D } from "../../shared/contracts/houseGeometry";
import { SceneBuilder } from "../../three/SceneBuilder";

// ── Exempelhus: en lugn skandinavisk villa, 2 plan, sadeltak ───────────────
const HERO_HOUSE: HouseGeometry3D = {
    building: {
        footprint: "rectangle",
        widthM: 13,
        depthM: 9,
        floors: 2,
        floorHeightM: 3,
        basementM: 0,
    },
    roof: {
        type: "gabled",
        pitchDeg: 38,
        ridgeDirection: "longitudinal",
        overhangM: 0.7,
        ridgeHeightM: 3.4,
    },
    materials: {
        facadeColor: "#ECE6D8",
        roofColor: "#23262b",
        windowColor: "#ccd8dd",
        trimColor: "#2a2622",
        foundationColor: "#6b6660",
        facadeMaterial: "vertical_cladding",
    },
    facades: {
        front: [
            // Bottenvåning: 2 fönster vid kanterna, dörr i mitten (xRel 0.5)
            { xRel: 0.2, yFloor: 0, widthRel: 0.13, heightRel: 0.48 },
            { xRel: 0.8, yFloor: 0, widthRel: 0.13, heightRel: 0.48 },
            // Övervåning: 2 fönster centrerade ovanför ground-fönstren
            { xRel: 0.2, yFloor: 1, widthRel: 0.13, heightRel: 0.4 },
            { xRel: 0.8, yFloor: 1, widthRel: 0.13, heightRel: 0.4 },
        ],
        back: [
            { xRel: 0.32, yFloor: 0, widthRel: 0.16, heightRel: 0.46 },
            { xRel: 0.68, yFloor: 0, widthRel: 0.16, heightRel: 0.46 },
            { xRel: 0.5, yFloor: 1, widthRel: 0.16, heightRel: 0.4 },
        ],
        left: [
            { xRel: 0.5, yFloor: 0, widthRel: 0.2, heightRel: 0.46 },
            { xRel: 0.5, yFloor: 1, widthRel: 0.16, heightRel: 0.38 },
        ],
        right: [
            { xRel: 0.5, yFloor: 0, widthRel: 0.2, heightRel: 0.46 },
            { xRel: 0.5, yFloor: 1, widthRel: 0.16, heightRel: 0.38 },
        ],
    },
    door: { wall: "front", xRel: 0.5, widthM: 1.0, heightM: 2.1, material: "wood_light" },
    meta: {
        style: "scandinavian",
        description: "Tvåvånings villa med sadeltak och stående träpanel.",
    },
    exteriorMaterial: "wood_siding_dark",
    accentMaterial: "wood_vertical",
    roofMaterial: "dark_metal",
    windowStyle: "modern_large",
    hasGutters: true,
    hasChimney: true,
    entrance: { volumeIndex: 0, side: "front", hasCanopy: true },
    environment: { groundType: "grass", hasTrees: true, treeCount: 7 },
};

function disposeGroup(root: THREE.Object3D): void {
    root.traverse((obj) => {
        const mesh = obj as THREE.Mesh;
        if (mesh.isMesh) {
            mesh.geometry?.dispose();
            const mat = mesh.material;
            if (Array.isArray(mat)) mat.forEach((m) => m.dispose());
            else mat?.dispose();
        }
    });
}

function HouseScene({ geometry }: { geometry: HouseGeometry3D }) {
    const { scene, gl } = useThree();
    const lightingRef = useRef<{ dispose: () => void } | null>(null);

    const built = useMemo(() => new SceneBuilder().build(geometry), [geometry]);

    useEffect(() => {
        lightingRef.current?.dispose();
        lightingRef.current = new SceneBuilder().applyEnvironment(scene, gl, built.buildingBBox);
        return () => {
            lightingRef.current?.dispose();
            lightingRef.current = null;
        };
    }, [built, scene, gl]);

    useEffect(() => {
        const g = built.group;
        return () => disposeGroup(g);
    }, [built.group]);

    return <primitive object={built.group} />;
}

export default function HeroHouse() {
    const reduce = useReducedMotion();
    const { building } = HERO_HOUSE;
    const volumes = HERO_HOUSE.volumes ?? [];

    // Kameramatte härledd ur byggnadens mått — identisk med House3DViewer.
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
    const camX = -camDist * 0.6;
    const camY = wallH * 0.5 + 3;
    const camZ = camDist * 0.9;

    return (
        <Canvas
            shadows
            camera={{ position: [camX, camY, camZ], fov: 40, near: 0.1, far: 1000 }}
            gl={{ antialias: true, powerPreference: "high-performance" }}
            frameloop={reduce ? "demand" : "always"}
            style={{ width: "100%", height: "100%" }}
        >
            <Suspense fallback={null}>
                <Environment files="/hdri/env.hdr" background={false} environmentIntensity={1.2} />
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
                <HouseScene geometry={HERO_HOUSE} />
                <OrbitControls
                    enableDamping
                    dampingFactor={0.06}
                    enablePan={false}
                    enableZoom
                    zoomSpeed={0.7}
                    minDistance={camDist * 0.5}
                    maxDistance={camDist * 1.8}
                    autoRotate={!reduce}
                    autoRotateSpeed={0.55}
                    minPolarAngle={0.55}
                    maxPolarAngle={Math.PI / 2 - 0.05}
                    target={[0, wallH * 0.4, 0]}
                />
            </Suspense>
        </Canvas>
    );
}
