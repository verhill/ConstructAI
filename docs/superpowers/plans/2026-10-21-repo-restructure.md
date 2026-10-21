# Omstrukturering till domänmoduler – implementationsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Flytta ConstructAI:s filer till domänmapparna Design, House3D och BuildingPermit, införa DI per modul och städa rotnivån, utan att ändra något beteende.

**Architecture:** Ren omorganisering. Alla flyttar görs med `git mv`. Backend flyttas först utan namespacebyte (bygget bevisar att inget beror på mappar), sedan synkas namespaces, sedan flyttas DI-rader ur `Program.cs`. Frontend flyttas sist med uppdaterade relativa importer. "Testerna" är att bygge, tester, lint och Swagger-specen är oförändrade mot en baslinje från `main`.

**Tech Stack:** .NET 9 (`backend/ConstructAI.slnx`), EF Core + Npgsql, xUnit, React 19 + TypeScript + Vite.

**Spec:** `docs/superpowers/specs/2026-10-21-repo-restructure-design.md`. Läs den först. Tabellerna i §4 och §5 är den auktoritativa flyttlistan; planen upprepar dem inte.

## Global Constraints

- Ingen metodkropp, inget villkor och ingen konstant ändras. Tillåtna radändringar: `namespace`, `using`, TS-importer, DI-rader som flyttas oförändrade, sökvägar i konfig och dokumentation (spec §2).
- `backend/ConstructAI.Api/Schemas/` flyttas inte.
- `backend/ConstructAI.Infrastructure/Migrations/` flyttas inte och redigeras inte.
- Domain behåller namespaces `ConstructAI.Domain.Entities` och `ConstructAI.Domain.Enums` (spec §4.1).
- Svenska i UI-text, kommentarer och commit-meddelanden.
- Varje commit avslutas med `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Inga betalda Gemini-, Claude- eller Voyage-anrop under verifiering.
- OneDrive kan ge tillfälliga MSBuild-cachefel. Kör om `dotnet build` (utan `-q`) innan ett fel räknas som verkligt. Vid "Permission denied" på `git mv` av en mapp: vänta, kör om, stäng VS Code/Visual Studio om det kvarstår.
- Agentval: Task 2–5 av `constructai-backend-dev`, Task 6 av `constructai-frontend`, slutverifiering av `constructai-test-verifier`.

## Review Focus

1. **Ignorerade filer lämnas kvar vid mappbyte.** `git mv constructai frontend` flyttar bara spårade filer. `node_modules/`, `dist/` och lokala filer stannar i en spökmapp `constructai/`. Förväntat: ingen `constructai/`-mapp finns efter Task 1. Pinnas i Task 1 steg 6.
2. **Swagger-schema byter namn tyst.** Om två DTO:er får samma enkla typnamn i olika namespaces ändras schema-id:n eller Swashbuckle kastar vid uppstart. Förväntat: `swagger.json` byte-identisk med baslinjen. Pinnas i Task 4 och 5.
3. **EF-modellen driftar.** Om `KnowledgeChunk` av misstag byter namespace matchar snapshoten inte längre. Förväntat: `has-pending-model-changes` rapporterar inga ändringar. Pinnas i Task 4.
4. **DI-registrering tappas vid flytt.** En rad som glöms bort syns först när en controller anropas. Förväntat: API startar i Development, där `ValidateOnBuild` redan är på, och alla controllers kan konstrueras. Pinnas i Task 5.
5. **Vite-ingången pekar fel.** `index.html` refererar `/src/main.tsx`. Förväntat: dev-servern laddar `/` utan 404 på main-modulen. Pinnas i Task 6.

---

### Task 0: Branch och baslinje

**Files:**
- Create: `C:\Users\hillv\AppData\Local\Temp\claude\baseline\` (utanför repot)

**Interfaces:**
- Produces: `baseline/swagger.json`, `baseline/dotnet-test.txt`, `baseline/tsc.txt`, `baseline/eslint.txt`. Alla senare tasks jämför mot dessa.

- [ ] **Step 1:** `git switch -c restructure/modules` från `main` (HEAD `2e065f3` eller senare). Kontrollera att `git status` bara visar ospårade `.claude/agent-memory/`.
- [ ] **Step 2:** `cd backend && dotnet test > baseline/dotnet-test.txt`. Förväntat: alla gröna. Notera antal tester.
- [ ] **Step 3:** Starta API: `dotnet run --project ConstructAI.Api` i bakgrunden. `appsettings.json` har `SeedOnStartup: false`, så inga externa anrop sker. Hämta `curl -s http://localhost:5162/swagger/v1/swagger.json > baseline/swagger.json`. Stoppa API:t.
- [ ] **Step 4:** `cd constructai && npx tsc -b > baseline/tsc.txt; npx eslint . > baseline/eslint.txt`. Förväntat: tsc ger exakt fyra TS6133-fel (`VolumeFactory.ts` `mat`, `WindowFactory.ts` `MULLION_Z`, `CASING_Z`, `addMullions`). eslint ger 12 errors och 2 warnings.

Ingen commit.

---

### Task 1: Rotstäd och namnbyte till `frontend/`

**Files:**
- Delete (spårade): `ConstructAI.slnx`, `server.err`, `.hintrc`
- Delete (ospårade/ignorerade): `obj/`, `.vs/`, `server.log`, `constructai.esproj`, `constructai.esproj.user`, `backend/backend-dev.log`, `constructai/dist/`, `constructai/node_modules/`, `constructai/constructai/`
- Rename: `constructai/` → `frontend/`
- Move: `frontend/prompts/houseSpecPrompt.md` → `frontend/docs/prompts/`, `frontend/Images/*.png` → `frontend/docs/shapes/`
- Modify: `CLAUDE.md`, `.claude/agents/constructai-frontend.md`, `.claude/agents/constructai-orchestrator.md`, `C:\Users\hillv\.claude\projects\C--Users-hillv-OneDrive-SUP-VT26-ConstructAI\memory\MEMORY.md`

**Interfaces:**
- Produces: frontendroten heter `frontend/`. Alla senare tasks använder den sökvägen.

- [ ] **Step 1:** Stoppa alla Vite- och dotnet-processer. Ta bort ospårade/ignorerade artefakter enligt listan ovan.
- [ ] **Step 2:** `git rm ConstructAI.slnx server.err .hintrc`.
- [ ] **Step 3:** `git mv constructai frontend`.
- [ ] **Step 4:** `git mv` prompts och Images enligt listan. `.vscode/` lämnas.
- [ ] **Step 5:** Ersätt `constructai/` med `frontend/` i de fyra dokumentationsfilerna. Ändra bara sökvägar, inte annan text. MEMORY.md ligger utanför repot och committas inte.
- [ ] **Step 6:** Verifiera: `test ! -e constructai && echo OK` ger `OK`. `grep -rn "constructai/" CLAUDE.md .claude/agents` ger inga träffar.
- [ ] **Step 7:** `cd frontend && npm install && npx tsc -b`. Förväntat: samma fyra fel som `baseline/tsc.txt`. `npx vite build` lyckas (chunk-varningen ~1,2 MB är väntad). `cd backend && dotnet build ConstructAI.slnx` grön.
- [ ] **Step 8:** Commit: `git add -A && git commit` med meddelandet "Städa rotnivån och döp om constructai till frontend".

---

### Task 2: Domain och Application till domänmappar

**Files:**
- Move enligt spec §4.1 och §4.2.
- Delete: `ConstructAI.Domain/Class1.cs`, `ConstructAI.Application/Class1.cs`, `ConstructAI.Application/Interface/IImageGenerationService.cs` (0 byte), sedan tomma mappar `Interface/`, `Interfaces/`, `Models/`, `Services/`, `Prompts/`, `Entities/`, `Enums/`.

**Interfaces:**
- Produces: mappar `Domain/{Design,BuildingPermit}`, `Application/{Design,House3D,BuildingPermit}/{Interfaces,Models,Services,Prompts}` enligt spec. Namespaces är **oförändrade** efter denna task.

- [ ] **Step 1:** `git mv` varje fil enligt tabellerna. Rör inte filinnehåll.
- [ ] **Step 2:** `git rm` de tre tomma filerna.
- [ ] **Step 3:** `dotnet build ConstructAI.slnx`. Förväntat: 0 fel, 0 varningar.
- [ ] **Step 4:** `dotnet test`. Förväntat: samma antal gröna som baslinjen.
- [ ] **Step 5:** `git log --follow --oneline ConstructAI.Application/House3D/Services/GeometryBuilderService.cs | wc -l` ger fler än 1.
- [ ] **Step 6:** Commit "Flytta Domain och Application till domänmappar".

---

### Task 3: Infrastructure, Api och Tests till domänmappar

**Files:**
- Move enligt spec §4.3, §4.4, §4.6.
- Delete: `ConstructAI.Infrastructure/Class1.cs`, tomma mappar `Anthropic/`, `Gemini/`, `OpenAI/`, `Voyage/`, `Providers/`, `Riksdagen/`, `Services/`, `Validation/`, `Prompts/`, `Persistence/Repositories/`, `Api/Controllers/`, `Api/Models/`, `Api/Services/`, `Api/Storage/`, `Api/Seed/`.
- Optional: ta bort `<Folder Include="Persistence\Migrations\" />` ur `ConstructAI.Infrastructure.csproj` (spec §10).

**Interfaces:**
- Produces: `Infrastructure/{Design,Design/Legacy,House3D,BuildingPermit,BuildingPermit/Embeddings,BuildingPermit/Riksdagen,Common}`, `Api/{Design,Design/Models,House3D,BuildingPermit,BuildingPermit/Seed}`, `Tests/House3D`. Namespaces fortfarande oförändrade.

- [ ] **Step 1:** `git mv` varje fil enligt tabellerna. `Api/Schemas/`, `Persistence/` (utom `Repositories/`), `Migrations/` och `DependencyInjection.cs` stannar.
- [ ] **Step 2:** `git rm ConstructAI.Infrastructure/Class1.cs`.
- [ ] **Step 3:** `dotnet build ConstructAI.slnx` 0 fel. `dotnet test` samma antal gröna. Testprojektets schemalänk fungerar, alltså passerar `JsonSchemaHouseSpecValidatorTests`.
- [ ] **Step 4:** Commit "Flytta Infrastructure, Api och Tests till domänmappar".

---

### Task 4: Namespaces följer mappar

**Files:**
- Modify: varje flyttad `.cs`-fil i Application, Infrastructure, Api och Tests (rad `namespace`), samt `using`-rader i alla filer som refererar dem, inklusive `Program.cs` och testfiler.
- Do not modify: något i `ConstructAI.Domain/` eller `Migrations/`.

**Interfaces:**
- Produces: namespace = `ConstructAI.<Projekt>.<mappväg med punkter>`. Exempel som senare tasks använder:
  - `ConstructAI.Application.Design.Interfaces`, `...Design.Models`, `...Design.Prompts` (ersätter `ConstructAI.Application.Prompt`)
  - `ConstructAI.Application.House3D.Interfaces`, `...House3D.Models`, `...House3D.Services`
  - `ConstructAI.Application.BuildingPermit.Interfaces` (DTOs och Services redan rätt)
  - `ConstructAI.Infrastructure.Design`, `...Design.Legacy`, `...House3D`, `...BuildingPermit`, `...BuildingPermit.Embeddings`, `...BuildingPermit.Riksdagen`, `...Common`
  - `ConstructAI.Api.Design`, `...Design.Models`, `...House3D`, `...BuildingPermit`, `...BuildingPermit.Seed`
  - `ConstructAI.Tests.House3D`

- [ ] **Step 1:** Byt `namespace`-rader. Använd IDE:ns "Sync namespace" eller sed per fil. Kontrollera efteråt med `git diff --stat` och `git diff | grep '^[-+]' | grep -vE '^[-+](namespace|using|\s*$)|^(\+\+\+|---)'`. Förväntat: ingen utdata, alltså bara namespace-, using- och tomrader ändrade.
- [ ] **Step 2:** Lägg till och ta bort `using` tills `dotnet build` ger 0 fel. Ta bort `using` som blivit överflödiga.
- [ ] **Step 3:** Lägg en `.editorconfig`-sektion eller `<NoWarn>IDE0130</NoWarn>` i `ConstructAI.Domain.csproj` med kommentaren `<!-- Namespaces låsta: EF-migrationer refererar ConstructAI.Domain.Entities.KnowledgeChunk som sträng. -->`. Det är den enda csproj-raden som läggs till.
- [ ] **Step 4:** `dotnet test` samma antal gröna.
- [ ] **Step 5:** `dotnet ef migrations has-pending-model-changes --project ConstructAI.Infrastructure --startup-project ConstructAI.Api`. Förväntat: "No changes have been made to the model since the last migration." Om kommandot kräver databasanslutning och den saknas: kör `dotnet ef migrations add VerifyNoChange` och kontrollera att `Up()` och `Down()` är tomma, och ta sedan bort den med `dotnet ef migrations remove`.
- [ ] **Step 6:** Starta API, hämta `swagger.json`, `diff` mot `baseline/swagger.json`. Förväntat: ingen skillnad.
- [ ] **Step 7:** Commit "Synka namespaces med domänmappar".

---

### Task 5: DI per modul

**Files:**
- Create: `backend/ConstructAI.Api/Design/DesignModule.cs`, `backend/ConstructAI.Api/House3D/House3DModule.cs`, `backend/ConstructAI.Api/BuildingPermit/BuildingPermitModule.cs`
- Modify: `backend/ConstructAI.Api/Program.cs` (registreringsblocket, i nuläget ungefär rad 54–148)

**Interfaces:**
- Produces:
  - `public static class DesignModule { public static IServiceCollection AddDesignModule(this IServiceCollection services, IConfiguration configuration) }` i namespace `ConstructAI.Api.Design`
  - `public static class House3DModule { public static IServiceCollection AddHouse3DModule(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment) }` i namespace `ConstructAI.Api.House3D`
  - `public static class BuildingPermitModule { public static IServiceCollection AddBuildingPermitModule(this IServiceCollection services, IConfiguration configuration) }` i namespace `ConstructAI.Api.BuildingPermit`

- [ ] **Step 1:** Skapa de tre klasserna. Klipp ut registreringsraderna ur `Program.cs` till rätt modul enligt fördelningen i spec §4.5. Byt `builder.Services` mot `services` och `builder.Configuration` mot `configuration`. Inget annat i raderna ändras, inklusive timeouts och headers.
- [ ] **Step 2:** I `House3DModule`: schemainläsningen blir `var schemaJson = File.ReadAllText(Path.Combine(environment.ContentRootPath, "Schemas", "house-3d-model.schema.json"));` följt av den befintliga `AddSingleton<IHouseSpecValidator>`-raden.
- [ ] **Step 3:** I `Program.cs`, där blocket stod: `builder.Services.AddDesignModule(builder.Configuration);`, `builder.Services.AddHouse3DModule(builder.Configuration, builder.Environment);`, `builder.Services.AddBuildingPermitModule(builder.Configuration);`. Kvar i `Program.cs`: Serilog, controllers, JSON-inställningar, Swagger, CORS, `AddInfrastructure`, `AddDbContext`, `AddMemoryCache` och startseedningen.
- [ ] **Step 4:** Kontroll att inga rader tappats: räkna `Add(Scoped|Singleton|Transient|HttpClient)` i `Program.cs` på `main` och summera samma mönster i `Program.cs` plus de tre modulerna på branchen. Förväntat: lika många.
- [ ] **Step 5:** `dotnet build` 0 fel, `dotnet test` samma antal gröna.
- [ ] **Step 6:** Starta API med launch-profilen `http` (Development). I Development är `ValidateOnBuild` och `ValidateScopes` redan på i `WebApplicationBuilder`, så en saknad registrering kraschar uppstarten. Förväntat: "Now listening on: http://localhost:5162" utan undantag. Hämta `swagger.json` och diffa mot baslinjen: ingen skillnad.
- [ ] **Step 7:** Commit "Flytta DI-registrering till moduler per domän".

---

### Task 6: Frontend till features-struktur

**Files:**
- Move enligt spec §5, inklusive `src/domain/model3d/houseGeometry.ts` → `src/shared/contracts/houseGeometry.ts`.
- Modify: importrader i alla flyttade filer och i filer som importerar dem, bland annat de nio filerna i `src/three/` som importerar `houseGeometry`. Modify `frontend/index.html`: `/src/main.tsx` → `/src/app/main.tsx`.
- Do not modify: något annat i `src/three/`.

**Interfaces:**
- Consumes: `frontend/` från Task 1.
- Produces: `src/app/`, `src/features/{home,design,building-permit-chat}/`, `src/shared/contracts/houseGeometry.ts`. Beroenderiktning: `features → three → shared`, `features → shared`. `three/` och `shared/` importerar aldrig från `features/`.

- [ ] **Step 1:** `git mv` alla filer enligt tabellen. Mappen `features/BuildingPermitChat` byter namn i två steg via en temporär mapp, eftersom Windows inte skiljer på versaler i sökvägar.
- [ ] **Step 2:** Uppdatera relativa importer tills `npx tsc -b` ger exakt de fyra felen från `baseline/tsc.txt`, nu med sökvägen `src/three/factories/...` oförändrad.
- [ ] **Step 3:** Kontroll av beroenderiktning: `grep -rn "features/" src/three src/shared` ger inga träffar.
- [ ] **Step 4:** Kontroll av att bara importer ändrats: `git diff -M | grep '^[-+]' | grep -vE '^[-+]\s*(import|from|\} from|export .* from)|^[-+]\s*$|^(\+\+\+|---)'` ger bara raden i `index.html`.
- [ ] **Step 5:** `npx vite build` lyckas. `npx eslint .` ger 12 errors och 2 warnings som baslinjen, med nya sökvägar.
- [ ] **Step 6:** `npm run dev`. Öppna `http://localhost:5173/` och `/concept`. Förväntat: båda renderar, ingen 404 i konsolen, chattwidgeten öppnas vid klick. Gör inga genereringsanrop.
- [ ] **Step 7:** Commit "Flytta frontend till features-struktur".

---

### Task 7: Dokumentation och slutverifiering

**Files:**
- Create: `docs/architecture/0001-domanmoduler.md`
- Modify: `CLAUDE.md` (avsnitten Layout, Frontend 3D rendering, och sökvägar till `ConceptPage`, `features/BuildingPermitChat`, `components/model3d`), `C:\Users\hillv\.claude\projects\...\memory\MEMORY.md` (Key Files-tabellerna)

- [ ] **Step 1:** Skriv ADR:en, högst en sida: beslutet (domänmappar i befintliga projekt, inte nya csproj), skälen, Domain-namespaceundantaget, DI-modulerna, och borttagningskandidaterna `Domain/Design/Concept.cs`, `Domain/Design/FloorPlan.cs` och `Infrastructure/Design/Legacy/*`.
- [ ] **Step 2:** Uppdatera filsökvägar i `CLAUDE.md` och MEMORY.md till de nya. Lägg till en rad i Layout: "Varje backendprojekt är uppdelat i domänmapparna Design, House3D och BuildingPermit; DI registreras per modul via `Add<Domän>Module()`."
- [ ] **Step 3:** Slutkörning från ren checkout: `dotnet build`, `dotnet test`, swagger-diff, `npx tsc -b`, `npx vite build`, `npx eslint .`. Alla matchar baslinjen.
- [ ] **Step 4:** Commit "Dokumentera modulstrukturen".
- [ ] **Step 5:** Visa `git log --oneline main..` för beställaren. Merge till `main` sker bara efter beställarens godkännande.
