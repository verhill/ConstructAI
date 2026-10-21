# ADR 0001 – Domänmoduler i befintliga projekt

Datum: 2026-10-21
Status: beslutad

## Sammanhang

Backend följde Clean Architecture i fyra projekt, men filerna inom varje projekt låg
efter teknisk typ (`Interfaces/`, `Models/`, `Services/`) eller efter leverantör
(`Anthropic/`, `Gemini/`, `Voyage/`). Den som ville förstå eller ta bort en pipeline fick
leta i många mappar. Frontend hade samma problem med `pages/`, `components/` och `domain/`.

## Beslut

- Varje backendprojekt delas i samma tre domänmappar: `Design`, `House3D` och
  `BuildingPermit`. Kod som delas av flera domäner ligger i `Infrastructure/Common/` eller
  `Infrastructure/Persistence/`.
- Modulerna är **mappar, inte egna csproj-projekt**. Tre moduler motiverar inte separata
  assemblies, och mappar kräver inga nya projektreferenser.
- Namespaces följer mapparna, **utom i Domain**. Där behålls `ConstructAI.Domain.Entities`
  och `ConstructAI.Domain.Enums`, eftersom EF-snapshoten och migrationernas Designer-filer
  refererar `KnowledgeChunk` med stränglitteralen `"ConstructAI.Domain.Entities.KnowledgeChunk"`.
  Ett byte skulle kräva handredigerade migrationer eller en tom omdöpningsmigration.
  IDE0130 är undertryckt i `ConstructAI.Domain.csproj`.
- DI registreras per modul: `AddDesignModule()`, `AddHouse3DModule()` och
  `AddBuildingPermitModule()` i `Api/<Domän>/<Domän>Module.cs`. `Program.cs` behåller
  tvärgående konfiguration.
- Frontend: `src/app/`, `src/features/{home,design,building-permit-chat}/`, `src/three/`
  och `src/shared/contracts/`. `houseGeometry.ts` är delat kontrakt eftersom 3D-motorn i
  `three/` använder det. Beroenderiktningen är `features → three → shared`.
- REST med camelCase-JSON som idag. Inget delat kontraktsprojekt mellan frontend och backend.

## Konsekvenser

- Att ta bort en modul innebär att radera mapparna med modulens namn och ett anrop i
  `Program.cs`. Det kräver fortfarande att inget annat refererar modulen. Persistens är
  gemensam och berörs separat.
- "Alla Claude-anrop på ett ställe" finns inte längre. Delad kunskap om samplingparametrar
  ligger i `Infrastructure/Common/AnthropicSamplingSupport.cs`.

## Borttagen kod

Följande togs bort i ett städpass 2026-10-21 eftersom ingen annan kod refererade den:

- Domain-klasserna `Concept` och `FloorPlan`. Persistensen använder `ConceptEntity` och
  `FloorPlanEntity` i Infrastructure. Domain har därför ingen `Design`-mapp.
- OpenAI-tjänsterna för bild och planlösning, som inte var registrerade i DI.
- En incheckad kopia av repot under `frontend/.claude/worktrees/`, med 154 filer.

## Framtida förstärkning

Generera TypeScript-typer från Swagger med `openapi-typescript` till
`frontend/src/shared/api/generated/`. Det kräver ingen backendändring.
