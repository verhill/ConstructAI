# ConstructAI – frontend

React 19, TypeScript, Vite, Tailwind CSS och React Three Fiber. Se
[projektets README](../README.md) för översikt och installation.

## Struktur

| Mapp | Innehåll |
|---|---|
| `src/app/` | Ingång (`main.tsx`), routing (`App.tsx`) och globala stilar |
| `src/features/home/` | Startsidan |
| `src/features/design/` | `ConceptPage` med planlösnings- och 3D-vyer |
| `src/features/building-permit-chat/` | Bygglovschatten som visas på alla sidor |
| `src/three/` | Deterministisk 3D-motor: `SceneBuilder` och factories |
| `src/shared/contracts/` | Typer som speglar backendens API, bland annat `HouseGeometry3D` |

Beroenden går i en riktning: `features → three → shared`. Koden i `three/` och `shared/`
importerar aldrig från `features/`.

`houseGeometry.ts` måste hållas i synk med `HouseGeometry3D` i backend.

## Kommandon

```powershell
npm install
npm run dev      # utvecklingsserver på http://localhost:5173
npm run build    # typkontroll och produktionsbygge
npm run lint     # ESLint
```

Backend förväntas på `http://localhost:5162`.

Vite varnar för en chunk på ungefär 1,2 MB vid bygget. Den kommer från Three.js och är väntad.
