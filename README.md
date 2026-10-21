# ConstructAI

[![CI](https://github.com/verhill/ConstructAI/actions/workflows/ci.yml/badge.svg)](https://github.com/verhill/ConstructAI/actions/workflows/ci.yml)

ConstructAI gör en textbeskrivning av ett hus till en konceptbild, en planlösning och en
3D-modell. En separat chattassistent besvarar frågor om bygglov utifrån aktuell lagtext
(plan- och bygglagen och Boverkets byggregler), med källhänvisningar.

Systemutvecklingsprojekt VT26.

## Funktioner

| Modul | Vad den gör | API |
|---|---|---|
| **Design** | Konceptbild med Gemini Imagen 4, planlösning som SVG och 3D-geometri med Claude | `/api/design` |
| **House3D** | Deterministisk 3D-pipeline: bildanalys, geometri utan LLM, mesh-scen. Cachas i 24 h | `/api/house3d` |
| **BuildingPermit** | RAG-chatt: lagtext från riksdagen.se, embeddings med Voyage, svar med Claude | `/api/buildingpermit`, `/api/admin/knowledge` |

3D-modellen renderas i webbläsaren av en egen deterministisk motor ovanpå Three.js.
Samma specifikation ger alltid exakt samma modell. Ingen AI-genererad renderingskod körs
på klienten.

## Arkitektur

```
frontend/  React 19 · TypeScript · Vite · Tailwind · React Three Fiber
   │  REST, camelCase-JSON
   ▼
backend/   ASP.NET Core (.NET 9) · Clean Architecture
   ├── Api             controllers och DI per modul
   ├── Application     interfaces, DTO:er, promptbyggare
   ├── Infrastructure  Claude, Gemini, Voyage, Cloudinary, Riksdagen, EF Core
   └── Domain          entiteter
   │
   ├── PostgreSQL      koncept, planlösningar, kunskapsbas
   └── Cloudinary      bilder
```

Backendprojekten är uppdelade efter samma tre domäner, `Design`, `House3D` och
`BuildingPermit`, med en mapp per domän där projektet har kod för den. En modul registrerar sina tjänster med `Add<Modul>Module()`. Bakgrunden
till uppdelningen finns i [ADR 0001](docs/architecture/0001-domanmoduler.md).

## Kom igång

### Förutsättningar

- [.NET SDK 9](https://dotnet.microsoft.com/download) eller senare
- [Node.js 22](https://nodejs.org/) eller senare
- PostgreSQL 16 eller senare
- API-nycklar för Anthropic, Google Gemini, Voyage AI och Cloudinary

### 1. Konfiguration

Hemligheter ligger i `backend/ConstructAI.Api/appsettings.Development.json`, som är
gitignorerad. Utgå från exempelfilen:

```powershell
cd backend/ConstructAI.Api
copy appsettings.Development.example.json appsettings.Development.json
```

Fyll sedan i anslutningssträng och API-nycklar.

### 2. Databas

```powershell
cd backend
dotnet ef database update --project ConstructAI.Infrastructure --startup-project ConstructAI.Api
```

### 3. Backend

```powershell
cd backend
dotnet run --project ConstructAI.Api
```

API:t körs på <http://localhost:5162>, med Swagger på `/swagger`.

### 4. Frontend

```powershell
cd frontend
npm install
npm run dev
```

Appen körs på <http://localhost:5173>. Backend tillåter bara anrop från den adressen.

## Projektstruktur

```
.
├── backend/
│   ├── ConstructAI.Api/             controllers, DI-moduler, JSON-scheman, seeddata
│   ├── ConstructAI.Application/     kontrakt och applikationslogik
│   ├── ConstructAI.Infrastructure/  externa tjänster, persistens och migrationer
│   ├── ConstructAI.Domain/          entiteter
│   └── ConstructAI.Tests/           xUnit
├── frontend/
│   └── src/
│       ├── app/                     ingång och globala stilar
│       ├── features/                home, design, building-permit-chat
│       ├── three/                   3D-motorn
│       └── shared/contracts/        delade typer, bland annat HouseGeometry3D
└── docs/
    ├── architecture/                arkitekturbeslut
    └── superpowers/                 specar och implementationsplaner
```

## Tester och kvalitet

```powershell
cd backend;  dotnet test
cd frontend; npm run lint; npm run build
```

GitHub Actions kör samma kontroller vid varje push och pull request.

## Dokumentation

- [ADR 0001 – Domänmoduler](docs/architecture/0001-domanmoduler.md)
- [Backend](backend/README.md)
- [Frontend](frontend/README.md)
