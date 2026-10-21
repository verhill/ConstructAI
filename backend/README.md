# ConstructAI – backend

ASP.NET Core-API på .NET 9 enligt Clean Architecture. Se [projektets README](../README.md)
för översikt och installation.

## Projekt

| Projekt | Ansvar | Beror på |
|---|---|---|
| `ConstructAI.Domain` | Entiteter och enums | inget |
| `ConstructAI.Application` | Interfaces, DTO:er, promptbyggare, ren logik | Domain |
| `ConstructAI.Infrastructure` | Claude, Gemini, Voyage, Cloudinary, Riksdagen, EF Core | Application, Domain |
| `ConstructAI.Api` | Controllers, DI-moduler, scheman, seeddata | alla |
| `ConstructAI.Tests` | xUnit | Application, Infrastructure |

Varje projekt har domänmapparna `Design`, `House3D` och `BuildingPermit`. Namespaces
följer mapparna, utom i Domain där `ConstructAI.Domain.Entities` behålls för
migrationernas skull.

## Lägga till en tjänst

1. Lägg interfacet i `Application/<Modul>/Interfaces/`.
2. Lägg implementationen i `Infrastructure/<Modul>/`.
3. Registrera den i `Api/<Modul>/<Modul>Module.cs`, inte i `Program.cs`.

## Kommandon

```powershell
dotnet build ConstructAI.slnx
dotnet run --project ConstructAI.Api
dotnet test
dotnet ef migrations add <Namn> --project ConstructAI.Infrastructure --startup-project ConstructAI.Api
dotnet ef database update --project ConstructAI.Infrastructure --startup-project ConstructAI.Api
```

`ConstructAI.Api.http` innehåller färdiga anrop för Visual Studio och Rider.
