// constructai/src/three/__tests__/SceneBuilder.test.ts
//
// Smoke-tester. Verifierar att SceneBuilder.build() inte kraschar för olika
// HouseSpec-varianter och att alla material-enums kan instansieras.
//
// Inga riktiga renderingstest — bara att kodvägen genomför kompileringen.
//
// Kräver vitest. Lägg till med:
//   npm i -D vitest @types/jsdom jsdom
// och sätt "test": "vitest" i package.json scripts.

import { describe, it, expect } from "vitest";
import * as THREE from "three";
import { SceneBuilder } from "../SceneBuilder";
import { MaterialLibrary, EXTERIOR_MATERIALS, ACCENT_MATERIALS, ROOF_MATERIALS } from "../MaterialLibrary";
import type { HouseGeometry3D } from "../../shared/contracts/houseGeometry";
import {
  buildLShapeRoofGeometry,
  lshapeApex,
  lshapeRoofParams,
  lshapeValleyEndpoints,
  lshapeHipEndpoints,
  LSHAPE_INNER_X,
  LSHAPE_INNER_Y,
} from "../factories/_roofGeometry";

function minimalSpec(): HouseGeometry3D {
  return {
    building: {
      footprint: "rectangle",
      widthM: 10, depthM: 8, floors: 2, floorHeightM: 2.7, basementM: 0,
    },
    roof: {
      type: "gabled", pitchDeg: 35, ridgeDirection: "longitudinal",
      overhangM: 0.5, ridgeHeightM: 2.5,
    },
    materials: {
      facadeColor: "#f1ede4", roofColor: "#1f2226",
      windowColor: "#1c1d20", trimColor: "#3a2a1f",
      foundationColor: "#6e6f6c",
    },
    facades: {
      front: [{ xRel: 0.5, yFloor: 1, widthRel: 0.15, heightRel: 0.45 }],
    },
    meta: { style: "scandi", description: "test" },
  };
}

function lShapeSpec(): HouseGeometry3D {
  const s = minimalSpec();
  s.building.footprint = "lshape";
  s.building.widthM = 12;
  s.building.depthM = 10;
  return s;
}

describe("SceneBuilder", () => {
  it("builds without throwing for minimal rectangular spec", () => {
    const builder = new SceneBuilder();
    expect(() => builder.build(minimalSpec())).not.toThrow();
  });

  it("builds without throwing for L-shape spec", () => {
    const builder = new SceneBuilder();
    expect(() => builder.build(lShapeSpec())).not.toThrow();
  });

  it("builds without throwing when extended fields are present", () => {
    const builder = new SceneBuilder();
    const spec: HouseGeometry3D = {
      ...minimalSpec(),
      exteriorMaterial: "red_panel",
      accentMaterial: "wood_vertical",
      roofMaterial: "dark_metal",
      roofPitchDegrees: 40,
      windowStyle: "modern_large",
      hasChimney: true,
      hasGutters: true,
      entrance: { volumeIndex: 0, side: "front", hasCanopy: true },
      environment: { groundType: "grass", hasTrees: true, treeCount: 6 },
    };
    expect(() => builder.build(spec)).not.toThrow();
  });

  it("returns a group with a non-empty bbox", () => {
    const builder = new SceneBuilder();
    const result = builder.build(minimalSpec());
    expect(result.group.children.length).toBeGreaterThan(0);
    expect(result.wallHeight).toBeGreaterThan(0);
    expect(result.buildingBBox.isEmpty()).toBe(false);
  });
});

describe("MaterialLibrary", () => {
  it("instantiates every exterior enum", () => {
    for (const key of EXTERIOR_MATERIALS) {
      expect(MaterialLibrary.exterior(key)).toBeDefined();
    }
  });

  it("instantiates every accent enum", () => {
    for (const key of ACCENT_MATERIALS) {
      expect(MaterialLibrary.accent(key)).toBeDefined();
    }
  });

  it("instantiates every roof enum", () => {
    for (const key of ROOF_MATERIALS) {
      expect(MaterialLibrary.roof(key)).toBeDefined();
    }
  });

  it("glassClear is a MeshPhysicalMaterial with transmission", () => {
    const g = MaterialLibrary.glassClear();
    expect(g.transmission).toBeGreaterThan(0);
  });
});

// ── L-shape roof geometry ──────────────────────────────────────────────────
describe("buildLShapeRoofGeometry", () => {
  const W = 12;
  const D = 10;
  const wallH = 5.4;
  const oh = 0.5;
  const tanP = Math.tan(THREE.MathUtils.degToRad(35));

  // Förväntade världs-koordinater baserade på LSHAPE_INNER_X/Y.
  const expectedInnerX = (LSHAPE_INNER_X - 0.5) * W;
  const expectedInnerZ = -(LSHAPE_INNER_Y - 0.5) * D;
  const expectedMidZmain = (-D / 2 + expectedInnerZ) / 2;
  const expectedMidXwing = (expectedInnerX + W / 2) / 2;

  it("apex sits on main bar's ridge at wing's x-centerline", () => {
    const p = lshapeRoofParams(W, D, wallH, tanP);
    const [ax, ay, az] = lshapeApex(p);
    expect(ax).toBeCloseTo(expectedMidXwing);
    expect(ay).toBeCloseTo(wallH + Math.min(p.mD, p.wW) / 2 * tanP);
    expect(az).toBeCloseTo(expectedMidZmain);
  });

  it("valley goes from inner concave-corner eave to apex", () => {
    const p = lshapeRoofParams(W, D, wallH, tanP);
    const [foot, apex] = lshapeValleyEndpoints(p, wallH, oh);
    expect(foot[0]).toBeCloseTo(expectedInnerX - oh);
    expect(foot[1]).toBeCloseTo(wallH);
    expect(foot[2]).toBeCloseTo(expectedInnerZ + oh);
    expect(apex).toEqual(lshapeApex(p));
  });

  it("hip goes from convex outer-corner eave to apex", () => {
    const p = lshapeRoofParams(W, D, wallH, tanP);
    const [foot, apex] = lshapeHipEndpoints(W, p, wallH, oh);
    expect(foot[0]).toBeCloseTo(+W / 2 + oh);
    expect(foot[1]).toBeCloseTo(wallH);
    expect(foot[2]).toBeCloseTo(expectedInnerZ + oh);
    expect(apex).toEqual(lshapeApex(p));
  });

  it("manifold: inga edges delas mer än 2 gånger; eave-boundary har exakt 7 segment", () => {
    const g = buildLShapeRoofGeometry(W, D, wallH, oh, tanP);
    const idx = g.getIndex();
    expect(idx).toBeTruthy();
    const pos = g.getAttribute("position") as THREE.BufferAttribute;

    // Kanonisera duplicerade flat-shading-vertices via positions-hash.
    const keyOf = (i: number) => {
      const x = Math.round(pos.getX(i) * 1000) / 1000;
      const y = Math.round(pos.getY(i) * 1000) / 1000;
      const z = Math.round(pos.getZ(i) * 1000) / 1000;
      return `${x},${y},${z}`;
    };
    const idMap = new Map<string, number>();
    const canon = (i: number) => {
      const k = keyOf(i);
      let id = idMap.get(k);
      if (id === undefined) { id = idMap.size; idMap.set(k, id); }
      return id;
    };

    const edgeCount = new Map<string, number>();
    const arr = idx!.array;
    for (let t = 0; t < arr.length; t += 3) {
      const a = canon(arr[t]);
      const b = canon(arr[t + 1]);
      const c = canon(arr[t + 2]);
      for (const [u, v] of [[a, b], [b, c], [c, a]] as const) {
        const ek = u < v ? `${u}-${v}` : `${v}-${u}`;
        edgeCount.set(ek, (edgeCount.get(ek) ?? 0) + 1);
      }
    }

    // (a) Ingen edge delas av >2 trianglar (3+ skulle vara non-manifold).
    for (const [edge, count] of edgeCount) {
      expect(count, `edge ${edge} should not be shared by >2 triangles`).toBeLessThanOrEqual(2);
    }

    // (b) Antalet boundary-edges (count = 1) ska vara exakt 7 — det är
    //     antalet eave-segment i L-formens perimeter:
    //     N + Eup + Edown + Sback + Wwing + Smain + Wmain.
    const boundary = [...edgeCount.values()].filter(c => c === 1).length;
    expect(boundary).toBe(7);
  });

  it("apex is shared by main north, both south slopes, and both wing slopes", () => {
    const g = buildLShapeRoofGeometry(W, D, wallH, oh, tanP);
    const pos = g.getAttribute("position") as THREE.BufferAttribute;
    const p = lshapeRoofParams(W, D, wallH, tanP);
    const [ax, ay, az] = lshapeApex(p);

    let apexCount = 0;
    for (let i = 0; i < pos.count; i++) {
      if (
        Math.abs(pos.getX(i) - ax) < 1e-3 &&
        Math.abs(pos.getY(i) - ay) < 1e-3 &&
        Math.abs(pos.getZ(i) - az) < 1e-3
      ) apexCount++;
    }
    // Apex förekommer i F1 (north), F2 (south west), F3 (south east), F4 (wing east), F5 (wing west).
    expect(apexCount).toBe(5);
  });
});
