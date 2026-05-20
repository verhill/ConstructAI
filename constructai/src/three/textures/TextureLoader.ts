// constructai/src/three/textures/TextureLoader.ts
//
// Manifest-baserad texture-cache med graceful fallback.
// Materialfabrikerna anropar tryLoad() — om path inte är registrerad
// returneras null och materialet renderas utan textur (flat PBR).
//
// När fysiska texturer placeras i public/textures/, anropa
// TextureLoader.registerAvailable('/textures/<file>.jpg', ...) vid app-init
// för att aktivera dem. Detta håller v1 visuellt korrekt även utan texturer.

import * as THREE from "three";

type LoadedEntry = { texture: THREE.Texture; refCount: number };

export class TextureLoader {
  private static readonly loader = new THREE.TextureLoader();
  private static readonly manifest = new Set<string>();
  private static readonly cache = new Map<string, LoadedEntry>();
  private static readonly missing = new Set<string>();

  /** Registrera paths som vi vet existerar i public/. */
  static registerAvailable(...paths: string[]): void {
    for (const p of paths) TextureLoader.manifest.add(p);
  }

  /**
   * Eagerly ladda alla registrerade paths så jpg-requests skickas direkt
   * vid app-start istället för att vänta tills första materialet byggs.
   * Loggar success/fail per fil — synligt direkt i DevTools console.
   */
  static preload(opts: {
    colorSpaceFor?: (path: string) => THREE.ColorSpace | undefined;
  } = {}): void {
    const paths = [...TextureLoader.manifest];
    console.info(`[TextureLoader] preload starting (${paths.length} paths)`);

    for (const path of paths) {
      if (TextureLoader.cache.has(path) || TextureLoader.missing.has(path)) continue;

      const colorSpace = opts.colorSpaceFor?.(path);
      const tex = TextureLoader.loader.load(
        path,
        (loaded) => {
          console.info(`[TextureLoader] ✓ ${path} (${loaded.image?.width}x${loaded.image?.height})`);
        },
        undefined,
        (err) => {
          const msg = err instanceof Error ? err.message : "load failed";
          console.warn(`[TextureLoader] ✗ ${path} — ${msg}`);
          TextureLoader.missing.add(path);
          TextureLoader.cache.delete(path);
        },
      );

      if (colorSpace) tex.colorSpace = colorSpace;
      tex.wrapS = THREE.RepeatWrapping;
      tex.wrapT = THREE.RepeatWrapping;

      TextureLoader.cache.set(path, { texture: tex, refCount: 0 });
    }
  }

  /** Manuell unregister — för dev-användning eller test-isolering. */
  static reset(): void {
    TextureLoader.manifest.clear();
    TextureLoader.cache.forEach(({ texture }) => texture.dispose());
    TextureLoader.cache.clear();
    TextureLoader.missing.clear();
  }

  /**
   * Returnerar en delad Texture om path är registrerad och laddningsbar.
   * Returnerar null om path saknas i manifestet eller laddning misslyckades.
   */
  static tryLoad(
    path: string,
    opts: {
      colorSpace?: THREE.ColorSpace;
      wrap?: THREE.Wrapping;
      anisotropy?: number;
    } = {},
  ): THREE.Texture | null {
    if (TextureLoader.missing.has(path)) return null;
    if (!TextureLoader.manifest.has(path)) return null;

    const existing = TextureLoader.cache.get(path);
    if (existing) {
      existing.refCount += 1;
      return existing.texture;
    }

    const tex = TextureLoader.loader.load(
      path,
      undefined,
      undefined,
      () => {
        // Sänkning till missing förhindrar framtida försök.
        TextureLoader.missing.add(path);
        TextureLoader.cache.delete(path);
      },
    );

    if (opts.colorSpace) tex.colorSpace = opts.colorSpace;
    if (opts.wrap) {
      tex.wrapS = opts.wrap;
      tex.wrapT = opts.wrap;
    } else {
      tex.wrapS = THREE.RepeatWrapping;
      tex.wrapT = THREE.RepeatWrapping;
    }
    if (opts.anisotropy) tex.anisotropy = opts.anisotropy;

    TextureLoader.cache.set(path, { texture: tex, refCount: 1 });
    return tex;
  }

  /** Disponera och rensa. För testbruk. */
  static disposeAll(): void {
    TextureLoader.cache.forEach(({ texture }) => texture.dispose());
    TextureLoader.cache.clear();
  }
}
