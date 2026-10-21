export type Vec2 = { xM: number; yM: number };

export function buildViewBox(widthM: number, depthM: number, pad = 0.5) {
  return `${-pad} ${-pad} ${widthM + pad * 2} ${depthM + pad * 2}`;
}

export function centroid(poly: Vec2[]) {
  const n = poly?.length ?? 0;
  if (!n) return { x: 0, y: 0 };
  const sx = poly.reduce((acc, p) => acc + p.xM, 0);
  const sy = poly.reduce((acc, p) => acc + p.yM, 0);
  return { x: sx / n, y: sy / n };
}
