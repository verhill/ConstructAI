// constructai/src/three/EnvironmentFactory.ts
//
// Bygger mark, grusgång, bakgrundsdome och (optionalt) vegetation.
// Returneras som en Group som SceneBuilder hängar in i scenen.

import * as THREE from "three";
import { MaterialLibrary } from "./MaterialLibrary";
import { VegetationFactory } from "./factories/VegetationFactory";
import type { HouseGeometry3D } from "../shared/contracts/houseGeometry";

const GROUND_RADIUS = 200;
const GROUND_SEGMENTS = 96;

export interface EnvironmentConfig {
  groundType: "grass" | "gravel" | "mixed";
  hasTrees: boolean;
  treeCount?: number;
  entranceSide?: "front" | "back" | "left" | "right";
  pathLengthM?: number;
}

export class EnvironmentFactory {
  static build(spec: HouseGeometry3D, config: EnvironmentConfig): THREE.Group {
    const group = new THREE.Group();
    group.name = "Environment";

    group.add(EnvironmentFactory.buildGround(config.groundType));
    group.add(EnvironmentFactory.buildSkyDome());

    const path = EnvironmentFactory.buildGravelPath(spec, config);
    if (path) group.add(path);

    if (config.hasTrees) {
      const trees = VegetationFactory.buildBirches(
        config.treeCount ?? 6,
        spec.building.widthM,
        spec.building.depthM,
      );
      group.add(trees);
    }

    return group;
  }

  // Mark är en stor disk som ligger lågt så att fundamentsskaftet sticker upp.
  // För "mixed" — gräs som bas + en grus-skiva runt entrén (görs som path).
  private static buildGround(type: EnvironmentConfig["groundType"]): THREE.Mesh {
    const geom = new THREE.CircleGeometry(GROUND_RADIUS, GROUND_SEGMENTS);
    const mat = type === "gravel"
      ? MaterialLibrary.groundGravel()
      : MaterialLibrary.groundGrass();

    const mesh = new THREE.Mesh(geom, mat);
    mesh.rotation.x = -Math.PI / 2;
    // Lite under Y=0 så fundamentsslab är synlig
    mesh.position.y = -0.31;
    mesh.receiveShadow = true;
    mesh.name = "Ground";
    return mesh;
  }

  // Stor bakgrundsdome med subtil gradient — ersätter platt himmelsfärg.
  // Renderas inifrån (BackSide) så vi alltid ser insidan.
  private static buildSkyDome(): THREE.Mesh {
    const geom = new THREE.SphereGeometry(400, 32, 16, 0, Math.PI * 2, 0, Math.PI / 2);
    const mat = new THREE.ShaderMaterial({
      side: THREE.BackSide,
      depthWrite: false,
      uniforms: {
        topColor: { value: new THREE.Color("#6ea6d8") },
        bottomColor: { value: new THREE.Color("#d6e1ec") },
      },
      vertexShader: /* glsl */ `
        varying vec3 vWorldPos;
        void main() {
          vec4 wp = modelMatrix * vec4(position, 1.0);
          vWorldPos = wp.xyz;
          gl_Position = projectionMatrix * viewMatrix * wp;
        }
      `,
      fragmentShader: /* glsl */ `
        uniform vec3 topColor;
        uniform vec3 bottomColor;
        varying vec3 vWorldPos;
        void main() {
          float h = clamp(vWorldPos.y / 300.0, 0.0, 1.0);
          gl_FragColor = vec4(mix(bottomColor, topColor, h), 1.0);
        }
      `,
    });
    const mesh = new THREE.Mesh(geom, mat);
    mesh.name = "SkyDome";
    return mesh;
  }

  // Grusgång framför entrén. Längd härleds från husdjupet + en marginal.
  private static buildGravelPath(
    spec: HouseGeometry3D,
    config: EnvironmentConfig,
  ): THREE.Mesh | null {
    const side = config.entranceSide ?? "front";
    const length = config.pathLengthM ?? 6;
    const width = 1.8;

    const geom = new THREE.PlaneGeometry(width, length);
    const mat = MaterialLibrary.groundGravel();
    const mesh = new THREE.Mesh(geom, mat);
    mesh.rotation.x = -Math.PI / 2;
    mesh.receiveShadow = true;
    mesh.name = "GravelPath";

    const W = spec.building.widthM;
    const D = spec.building.depthM;
    // Lyft minimalt så vi inte z-fightar med marken.
    const Y = -0.3 + 0.005;

    switch (side) {
      case "front":
        mesh.position.set(0, Y, D / 2 + length / 2);
        break;
      case "back":
        mesh.position.set(0, Y, -(D / 2 + length / 2));
        break;
      case "left":
        mesh.position.set(-(W / 2 + length / 2), Y, 0);
        mesh.rotation.z = Math.PI / 2;
        break;
      case "right":
        mesh.position.set(W / 2 + length / 2, Y, 0);
        mesh.rotation.z = Math.PI / 2;
        break;
      default:
        return null;
    }
    return mesh;
  }
}
