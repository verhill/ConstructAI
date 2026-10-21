# ConstructAI – omstrukturering av repot till domänmoduler

Datum: 2026-10-21
Status: utkast, väntar på godkännande

## 1. Avsikt och varför

ConstructAI består idag av en välskiktad .NET 9-backend (Clean Architecture i fyra
projekt plus tester) och en React 19-frontend. Koden fungerar och ska **inte** skrivas
om. Problemet är hur filerna är sorterade: inom varje backendprojekt ligger de efter
teknisk typ (`Interfaces/`, `Models/`, `Services/`) och i Infrastructure efter
leverantör (`Anthropic/`, `Gemini/`, `Voyage/`). Den som vill förstå eller ta bort
exempelvis House3D-pipelinen måste leta i fyra mappar per projekt. Undantaget är
BuildingPermit, som redan ligger samlad per domän i Application. Den modellen ska
spridas till resten.

Målet är att varje domän ska vara en mapp med samma namn i varje projekt, så att
"ta bort en modul" blir "radera mapparna med det namnet och en rad i Program.cs".

## 2. Mål, icke-mål, anti-mål

**Mål**
- Tre domänmoduler synliga med samma namn i Domain, Application, Infrastructure, Api
  och Tests: `Design`, `House3D`, `BuildingPermit`. I frontenden heter
  features-mapparna `home`, `design` och `building-permit-chat` (kebab-case som
  övrig frontendkod). House3D saknar UI och får ingen frontendmapp (§5).
- DI-registrering per modul (`AddDesignModule()` osv.) i stället för en lång lista i
  `Program.cs`.
- Namespaces följer mapparna.
- Ren rotnivå: bara `backend/`, `frontend/`, `docs/`, `.github/`, `.claude/` och
  konfigurationsfiler.
- Historik bevaras (`git mv`).

**Icke-mål**
- Ingen CQRS-införing, inga Commands/Handlers/Events.
- Inget byte från React till Vue.
- Inga nya csproj-projekt per modul. Tre moduler motiverar inte separata assemblies;
  mappar räcker och undviker nya projektreferenser.
- Inget delat kontraktsprojekt mellan frontend och backend (se §7).
- Ingen ändring av beteende, API-ytor, databasschema, migrationer eller prompts.

**Anti-mål (räknas som misslyckande även om allt bygger)**
- Att någon metodkropp, villkor eller konstant ändras. Enbart dessa radtyper får
  röras: `namespace`, `using`, importrader i TS, DI-registreringsrader som flyttas
  oförändrade, samt sökvägar i konfig/dokumentation.
- Att `Api/Schemas/` flyttas (sökvägsbunden, se §3).
- Att migrationshistoriken bryts (`Migrations/` och `ConstructAIDbContextModelSnapshot.cs`
  flyttas inte; endast `using`-rader får uppdateras).
- Att UI-text eller domänkod byter språk; svenska behålls.

## 3. Begränsningar och bundna sökvägar

Inventering 2026-10-20 visar att dessa ställen är bundna till mappar och sätter ramar:

| Ställe | Bindning | Konsekvens |
|---|---|---|
| `Api/Program.cs` rad 146 | `Path.Combine(ContentRootPath, "Schemas", "house-3d-model.schema.json")` | `Api/Schemas/` stannar |
| `Tests/ConstructAI.Tests.csproj` rad 28–30 | `<None Include="../ConstructAI.Api/Schemas/house-3d-model.schema.json" Link=...>` | samma |
| `Infrastructure.csproj` rad 24 | `<Folder Include="Persistence\Migrations\" />` pekar på en mapp som inte finns (migrationer ligger i `Migrations/`) | harmlös; får tas bort som städ |
| Frontend | inga alias i `vite.config.ts`/`tsconfig`; alla importer är relativa | varje flyttad TS-fil kräver uppdaterade importrader |
| `CLAUDE.md`, `.claude/agents/constructai-frontend.md`, `.claude/agents/constructai-orchestrator.md` | hänvisar till `constructai/` | uppdateras vid namnbyte till `frontend/` |
| `.gitignore` | ignorerar `*.esproj`, `*.log`, `obj/` men inte `*.err`, `docs/debug/` | kompletteras |
| `Api/Program.cs` | CORS låst till `http://localhost:5173` | påverkas inte |

Verifierat ouppkopplat (ingen referens utanför den egna filen):
`Domain/Class1.cs`, `Application/Class1.cs`, `Infrastructure/Class1.cs` (tomma
mallklasser), `Application/Interface/IImageGenerationService.cs` (0 byte, dubblett av
`Interfaces/IImageGenerationService.cs`), `Domain/Concept.cs`, `Domain/FloorPlan.cs`
(controllern använder `Infrastructure/Persistence/Entities/ConceptEntity` och
`FloorPlanEntity` i stället).

## 4. Backend – målstruktur

Princip: **samma tre domänmappar i varje projekt**. Filer som delas av fler än en
domän hamnar i `Common/` eller stannar i `Persistence/`. Ingen fil byter projekt.

### 4.1 ConstructAI.Domain

| Idag | Mål |
|---|---|
| `Concept.cs` | `Design/Concept.cs` (borttagningskandidat, se §9) |
| `FloorPlan.cs` | `Design/FloorPlan.cs` (borttagningskandidat, se §9) |
| `Entities/KnowledgeChunk.cs` | `BuildingPermit/KnowledgeChunk.cs` |
| `Enums/KnowledgeSourceType.cs` | `BuildingPermit/KnowledgeSourceType.cs` |
| `Class1.cs` | tas bort |

**Undantag från "namespaces följer mappar": Domain behåller sina nuvarande
namespaces** (`ConstructAI.Domain.Entities` för `KnowledgeChunk`, `Concept`,
`FloorPlan`, och `ConstructAI.Domain.Enums` för `KnowledgeSourceType`). Skäl:
EF-snapshoten och tre Designer-filer i `Migrations/` refererar entiteten med
stränglitteralen `"ConstructAI.Domain.Entities.KnowledgeChunk"`. Ett namespacebyte
skulle antingen kräva handredigerade migrationsfiler eller en tom
omdöpningsmigration, och båda bryter anti-målet om orörd migrationshistorik.
Filerna flyttas ändå till domänmapparna. Byggaren undertrycker IDE0130 för
Domain-projektet med en kommentar som förklarar varför. Byggaren kontrollerar med
`dotnet ef migrations has-pending-model-changes` att ingen modelländring uppstått.

### 4.2 ConstructAI.Application

| Idag | Mål |
|---|---|
| `Interfaces/IImageGenerationService.cs` | `Design/Interfaces/` |
| `Interfaces/IFlorPlanGenerationService.cs` | `Design/Interfaces/` (stavfelet behålls; byte vore kodändring av typnamn) |
| `Interfaces/I3DModelGenerationService.cs` | `Design/Interfaces/` |
| `Models/Image/ConceptImageGenerationResult.cs` | `Design/Models/` |
| `Models/FloorPlan/FloorPlanSpecDto.cs`, `FloorPlanSvgResult.cs` | `Design/Models/` |
| `Models/Model3D/HouseGeometry3DResult.cs` | `Design/Models/` |
| `Prompts/PromptBuilder.cs` | `Design/Prompts/` |
| `Interfaces/IClaude3DPromptService.cs`, `IClaude3DGenerationService.cs`, `ICloudinaryImageService.cs`, `IGeometryBuilderService.cs`, `IHouseSpecValidator.cs` | `House3D/Interfaces/` |
| `Models/House3D/*` (4 filer) | `House3D/Models/` |
| `Services/GeometryBuilderService.cs` | `House3D/Services/` |
| `Interfaces/IBuildingPermitService.cs`, `IBuildingPermitChatProvider.cs`, `IEmbeddingProvider.cs`, `IKnowledgeRepository.cs`, `ILawSourceProvider.cs`, `EmbeddingConnectivityResult.cs` | `BuildingPermit/Interfaces/` |
| `BuildingPermit/DTOs/*`, `BuildingPermit/Services/*` | oförändrat |
| `Interface/IImageGenerationService.cs` (tom) | tas bort |
| `Class1.cs` | tas bort |

Namespaces: `ConstructAI.Application.<Domän>.<Undermapp>`, t.ex.
`ConstructAI.Application.House3D.Interfaces`. `PromptBuilder` har idag namespace
`ConstructAI.Application.Prompt` (singular) och blir `ConstructAI.Application.Design.Prompts`.

### 4.3 ConstructAI.Infrastructure

| Idag | Mål |
|---|---|
| `Gemini/GeminiImageService.cs` | `Design/GeminiImageService.cs` |
| `Anthropic/ClaudeFloorPlanService.cs` | `Design/ClaudeFloorPlanService.cs` |
| `Anthropic/Claude3DModelService.cs` | `Design/Claude3DModelService.cs` |
| `OpenAI/OpenAiImageService.cs`, `OpenAI/FloorPlan/OpenAIFloorPlanGenerationService.cs` | `Design/Legacy/` (ej inkopplade i DI, behålls) |
| `Anthropic/Claude3DPromptAnalysisService.cs`, `Claude3DGenerationService.cs` | `House3D/` |
| `Services/CloudinaryImageService.cs` | `House3D/CloudinaryImageService.cs` |
| `Validation/JsonSchemaHouseSpecValidator.cs` | `House3D/JsonSchemaHouseSpecValidator.cs` |
| `Anthropic/ClaudeBuildingPermitProvider.cs` | `BuildingPermit/` |
| `Prompts/BuildingPermitSystemPrompt.cs` | `BuildingPermit/` |
| `Voyage/VoyageEmbeddingProvider.cs`, `Providers/SimpleHashEmbeddingProvider.cs` | `BuildingPermit/Embeddings/` |
| `Riksdagen/LawTextParser.cs`, `RiksdagenLawSourceProvider.cs` | `BuildingPermit/Riksdagen/` |
| `Persistence/Repositories/KnowledgeRepository.cs` | `BuildingPermit/KnowledgeRepository.cs` |
| `Anthropic/AnthropicSamplingSupport.cs` | `Common/AnthropicSamplingSupport.cs` |
| `Persistence/ConstructAIDbContext.cs`, `Persistence/Entities/*`, `Persistence/Configurations/*` | oförändrat |
| `Migrations/*` | oförändrat läge |
| `DependencyInjection.cs` | oförändrat (behåller `AddInfrastructure` för DbContext) |
| `Class1.cs` | tas bort |

Motivering för domän framför leverantör: det är modulborttagning som ska vara lätt.
Delad Claude-kunskap (samplingparametrar) samlas i `Common/AnthropicSamplingSupport`.

Obs: tre av filerna i `Anthropic/` (`Claude3DGenerationService.cs`,
`Claude3DModelService.cs`, `Claude3DPromptAnalysisService.cs`) och
`AnthropicSamplingSupport.cs` har ocommittade ändringar i arbetskatalogen
2026-10-20. De måste committas eller stashas av beställaren innan session 2.

### 4.4 ConstructAI.Api

| Idag | Mål |
|---|---|
| `Controllers/DesignController.cs` | `Design/DesignController.cs` |
| `Models/GenerateConceptImageRequest.cs`, `GenerateConceptImageResponse.cs`, `Generate3DModelRequest.cs`, `Models/FloorPlan/*` | `Design/Models/` |
| `Services/FloorPlanTransformService.cs`, `Services/CloudinaryImageStore.cs`, `Storage/ConceptStorage.cs` | `Design/` |
| `Controllers/House3DController.cs` | `House3D/House3DController.cs` |
| `Controllers/BuildingPermitController.cs`, `KnowledgeAdminController.cs` | `BuildingPermit/` |
| `Seed/BuildingPermit/*` | `BuildingPermit/Seed/` |
| `Schemas/*` | **oförändrat** (sökvägsbundet) |
| `Program.cs`, `appsettings*.json`, `Properties/` | oförändrat läge |

Controllers hittas av ASP.NET via attribut och assembly-skanning, inte via mapp, så
flytten påverkar inte routing. Controller-namespaces blir `ConstructAI.Api.<Domän>`.

### 4.5 DI per modul (rör kod, godkänt 2026-10-21)

Tre nya statiska klasser i Api, en per domänmapp:

```
Api/Design/DesignModule.cs                  AddDesignModule(this IServiceCollection, IConfiguration)
Api/House3D/House3DModule.cs                AddHouse3DModule(this IServiceCollection, IConfiguration, IHostEnvironment)
Api/BuildingPermit/BuildingPermitModule.cs  AddBuildingPermitModule(this IServiceCollection, IConfiguration)
```

Regel: registreringsraderna **klipps ut och klistras in oförändrade** från
`Program.cs` (rad 54–148 i nuläget), inklusive HttpClient-konfiguration och
timeouts. Där en rad läser `builder.Configuration` blir det modulmetodens
`configuration`-parameter; det är enda tillåtna ändringen i raderna.
`Program.cs` behåller det tvärgående: Serilog, controllers, Swagger, CORS,
`AddInfrastructure`, `AddMemoryCache`, `AddDbContext` (rad 66), JSON-inställningar
och startseedningen (rad 152–158), eftersom den körs på `app`, inte på `services`.

Schemainläsningen (rad 146–148) är `await File.ReadAllTextAsync` i top-level-kod.
Den flyttar in i `AddHouse3DModule` som synkron `File.ReadAllText` med samma
sökväg (`"Schemas"`). Det är en minimal, uttryckligen godkänd avvikelse från
"oförändrat", eftersom en extension-metod på `IServiceCollection` inte bör vara async.
Alternativ om beställaren hellre vill: låt schemaraderna stanna i `Program.cs`.

Fördelning av dagens rader:
- **Design:** Gemini-HttpClient, `PromptBuilder`, `IImageGenerationService`, `IConceptStore`,
  `IImageStore`, `IFloorPlanGenerationService`-HttpClient, `I3DModelGenerationService`-HttpClient.
- **House3D:** Cloudinary-, Anthropic3DPrompt-, Anthropic3D-HttpClients, `ICloudinaryImageService`,
  `IClaude3DPromptService`, `IClaude3DGenerationService`, `IGeometryBuilderService`,
  `IHouseSpecValidator`.
- **BuildingPermit:** AnthropicChatBot-, Voyage-, Riksdagen-HttpClients, `IBuildingPermitChatProvider`,
  `IEmbeddingProvider`, `IKnowledgeRepository`, `IBuildingPermitService`, `BuildingPermitSeeder`,
  `ILawSourceProvider`, `LawIngestionService`.

Registreringsordningen mellan modulerna påverkar inte beteendet (ingen tjänst
registreras två gånger), så anropsordningen i `Program.cs` blir Design, House3D,
BuildingPermit.

### 4.6 ConstructAI.Tests

`GeometryBuilderServiceTests.cs` och `JsonSchemaHouseSpecValidatorTests.cs` flyttas
till `House3D/`. Namespace `ConstructAI.Tests.House3D`. Schema-länken i csproj
rörs inte. `CLAUDE.md`:s filterexempel
(`--filter "FullyQualifiedName~GeometryBuilderServiceTests"`) fungerar oförändrat.

## 5. Frontend – målstruktur

React behålls. Mappen `constructai/` döps om till `frontend/` (mitt val, se §9).
Importer är relativa, så varje flytt medför uppdaterade importrader; ingen annan
ändring i `.tsx/.ts`-filer. `index.html` pekar på `/src/main.tsx` och måste
uppdateras till `/src/app/main.tsx`.

| Idag (`src/`) | Mål (`src/`) |
|---|---|
| `main.tsx`, `App.tsx`, `App.css`, `index.css` | `app/` |
| `assets/react.svg` | `app/assets/` |
| `pages/HomePage.tsx`, `components/home/HeroHouse.tsx` | `features/home/` |
| `pages/ConceptPage.tsx` | `features/design/ConceptPage.tsx` |
| `components/floorplan/*` (3 filer) | `features/design/floorplan/` |
| `domain/floorplan/*` (3 filer) | `features/design/floorplan/domain/` |
| `components/model3d/*` (2 filer) | `features/design/model3d/` |
| `domain/model3d/houseGeometry.ts` | `shared/contracts/houseGeometry.ts` (delas av `three/` och `features/design/`) |
| `domain/house/*` (2 filer) | `features/design/domain/` |
| `features/BuildingPermitChat/*` | `features/building-permit-chat/` |
| `three/*` inkl. `__tests__/` | oförändrat; ramverksoberoende motor |

`houseGeometry.ts` är frontendens spegel av backendens `HouseGeometry3D` och
importeras idag av nio filer i `three/` (`SceneBuilder`, `SpecResolver`,
`EnvironmentFactory`, fem factories och testet). Den läggs därför i
`shared/contracts/`, inte i `features/`. Beroenderiktningen blir
`features/ → three/ → shared/` och `features/ → shared/`. `three/` och `shared/`
får aldrig importera från `features/`.

Inte i scope men noterat: `ConceptPage.tsx` (1 149 rader) har tre inline `fetch` mot
hårdkodat `http://localhost:5162`, medan chatten använder `API_BASE` i `api.ts`. En
gemensam `shared/config/api.ts` är nästa naturliga steg men ändrar kod.

Utanför `src/`: varken `prompts/houseSpecPrompt.md` eller `Images/*.png` (fem
formbilder) refereras från frontend- eller backendkod (grep 2026-10-21; formbilderna
hämtas via Cloudinary-URL:er). De flyttas till `frontend/docs/prompts/` respektive
`frontend/docs/shapes/` som referensmaterial. `constructai/constructai/`
(tom mapp) tas bort.

## 6. Rotnivå

```
ConstructAI/
├── backend/
├── frontend/              (f.d. constructai/)
├── docs/
│   ├── architecture/      kort ADR om modulindelningen
│   ├── superpowers/specs/ arbetsdokument (denna fil)
│   └── debug/             gitignorerad
├── .github/
├── .claude/
├── .vscode/               gitignorerad, lämnas orörd
├── CLAUDE.md  CHANGELOG.md  .gitignore  .gitattributes
```

Ingen root-`README.md` skapas; `frontend/README.md` följer med i namnbytet.
`constructai/dist/` och `constructai/node_modules/` är gitignorerade byggartefakter.
De tas bort före namnbytet och återskapas med `npm install` och `npm run build`.

Tas bort från roten: `obj/`, `.vs/`, `server.log`, `server.err`, `.hintrc`,
`constructai.esproj`, `constructai.esproj.user`, `ConstructAI.slnx` (Visual
Studio-skal som bara pekar på esproj-filen; den riktiga lösningen är
`backend/ConstructAI.slnx`). `backend/backend-dev.log` tas bort. `.gitignore`
kompletteras med `*.err`, `docs/debug/`, `.playwright-mcp/`.

`.claude/agent-memory/` lämnas ospårad som idag; beställaren avgör separat om den
ska checkas in.

`CLAUDE.md` uppdateras: sökvägar `constructai/` → `frontend/`, layoutavsnittet
beskriver domänmapparna. Samma sökvägsbyte i `.claude/agents/constructai-frontend.md`
och `constructai-orchestrator.md`, och i projektets memory-fil `MEMORY.md` (Key Files-tabellen).

## 7. Kontrakt frontend ↔ backend

REST som idag, camelCase-JSON. Inget delat kontraktsprojekt: det blir en tredje
byggartefakt för två konsumenter. Dagens de facto-kontrakt är `houseGeometry.ts`
som speglar `HouseGeometry3D` och JSON-schemana i `Api/Schemas/`. Rekommenderad
framtida förstärkning, utanför denna plan: generera TS-typer från Swagger med
`openapi-typescript` till `frontend/src/shared/api/generated/`. Kräver ingen
backendändring.

## 8. Sessioner, ordning och verifiering

Allt arbete sker på en branch `restructure/modules` från `main`. Varje session är en
eller flera commits. Flytt sker med `git mv`. Ingen session börjar förrän föregående
är grön.

**Känt utgångsläge:** `npm run build` på `main` misslyckas redan med fyra TS6133-fel
(oanvända deklarationer: `mat` i `VolumeFactory.ts`, `MULLION_Z`, `CASING_Z` och
`addMullions` i `WindowFactory.ts`). De rättas inte i denna plan eftersom det vore
kodändring. "Grönt" för frontend betyder därför: exakt samma fyra fel, inga nya, och
`npx vite build` lyckas.

**Före session 1:** spara referensdata från nuvarande `main`:
`swagger/v1/swagger.json` från körande API, och utdata från `dotnet test` och
`npm run build`.

| # | Innehåll | Rör kod? | Klart när |
|---|---|---|---|
| 1 | Rotstäd (§6), `.gitignore`, namnbyte `constructai/` → `frontend/`, uppdatera `CLAUDE.md`, agentfiler, MEMORY.md | Nej | `dotnet build`, `npm run build` gröna från nya sökvägar |
| 2 | Backend-filflytt (§4.1–4.4, 4.6) **utan** namespacebyte; ta bort Class1 ×3 och tom interfacefil | Nej | `dotnet build ConstructAI.slnx` och `dotnet test` gröna; `git log --follow` visar historik på ett stickprov |
| 3a | Namespaces följer mappar i Application, Infrastructure, Api och Tests (Domain undantaget, §4.1) | Ja, mekaniskt | build + test gröna; ingen pending model change |
| 3b | DI-moduler (§4.5) | Ja, mekaniskt | build + test gröna; API startar i Development med `ValidateOnBuild`/`ValidateScopes` påslaget tillfälligt lokalt (inte committat), så att alla registreringar löses vid uppstart; `swagger.json` identisk med referensen. Inga betalda AI-anrop görs i verifieringen. |
| 4 | Frontend-flytt (§5) och importrader | Bara importer + `index.html` | `npm run build`, `npm run lint` gröna (inga nya lintfel jämfört med referens); `/` och `/concept` renderar; chattwidgeten öppnas |
| 5 (valfri) | `shared/config/api.ts`, OpenAPI-typgenerering | Ja | separat beslut |

Agentval enligt CLAUDE.md: session 2–3 körs av `constructai-backend-dev`, session 4
av `constructai-frontend`, verifiering efter varje av `constructai-test-verifier`.

Merge till `main` sker först när alla sessioner 1–4 är gröna och beställaren godkänt.

## 9. Beslut

**Fattade av beställaren**
- Backendkoden behålls i sin helhet; ingen logik ändras eller tas bort (2026-10-20).
- Session 3 får ändra `Program.cs` (flytta registreringsrader) och namespace-/using-rader (2026-10-21).

**Mina val**
- `constructai/` döps om till `frontend/`. Skäl: `backend/` + `frontend/` är den
  tydligaste separationen. Kostnad: sökvägsbyte i `CLAUDE.md`, två agentfiler och MEMORY.md.
- De tre tomma `Class1.cs` och den tomma `Interface/IImageGenerationService.cs` tas
  bort. De innehåller ingen kod, så regeln "ingen kod tas bort" träffas inte.
- `Domain/Concept.cs` och `Domain/FloorPlan.cs` **flyttas** men tas inte bort, trots
  att ingen refererar dem. De innehåller kod. Markeras som borttagningskandidater i ADR:en.
- `OpenAI/*` behålls i `Infrastructure/Design/Legacy/` av samma skäl.
- Infrastructure sorteras efter domän, inte leverantör (§4.3).
- Frontendens `three/` lämnas utanför `features/`, och `houseGeometry.ts` blir delat kontrakt i `shared/contracts/`.
- `AddDbContext`-dubbletten i `Program.cs` lämnas orörd.
- Schemainläsningen blir synkron inne i `AddHouse3DModule` (§4.5).
- Domain behåller sina namespaces för att skydda migrationshistoriken (§4.1).
- Verifieringen gör inga betalda Gemini-, Claude- eller Voyage-anrop. DI-validering vid uppstart och swagger-jämförelse ersätter dem (§8).
- Ingen root-README skapas. `.vscode/` lämnas, `dist/` och `node_modules/` återskapas (§6).
- Frontendens features-namn följer kebab-case och House3D får ingen frontendmapp (§2, §5).

## 10. Lämnas åt byggaren

- Exakt ordning på `git mv` inom en session, inom ramen i §8.
- Om `Infrastructure.csproj` rad 24 (`<Folder Include="Persistence\Migrations\" />`) tas bort.
- Hur `using`-rader sorteras efter namespacebytet.
- Formulering av ADR:en i `docs/architecture/`.
