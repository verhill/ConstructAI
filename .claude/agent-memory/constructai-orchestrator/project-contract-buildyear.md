---
name: project-contract-buildyear
description: buildYear-fältet i Meta3D — placering, typ och delegeringsmönster
metadata:
  type: project
---

`buildYear` lades till 2026-06-11 som `int?` i `Meta3D`-record (backend) och `number?` i `Meta3D`-interface (frontend).

Placerat i `meta`-blocket (style/description), inte i building-blocket.

**Why:** meta är tolknings-/kontextuellt data, inte geometri. buildYear är designattribut av samma karaktär.

**How to apply:** Framtida fält av liknande karaktär (estetiska, kulturella, kontextuella) hör i meta. Geometriska mått hör i building/roof/facades.

Backend: `JsonSchemaHouseSpecValidator` validerar `House3DModel` (meshes/lights), NOT `HouseGeometry3DResult` — inga schema-ändringar behövdes för detta tillägg.

Berörda filer:
- `backend/ConstructAI.Application/Models/Model3D/HouseGeometry3DResult.cs` — Meta3D record
- `backend/ConstructAI.Infrastructure/Anthropic/Claude3DModelService.cs` — ParseMeta + system-prompt
- `backend/ConstructAI.Application/Services/GeometryBuilderService.cs` — deterministisk pipeline
- `frontend/src/shared/contracts/houseGeometry.ts` — Meta3D interface
- `frontend/src/features/design/ConceptPage.tsx` — informationspanel (rad ~1030)
