using ConstructAI.Application.BuildingPermit.Services;
using ConstructAI.Infrastructure;
using ConstructAI.Infrastructure.Persistence;
using ConstructAI.Api.BuildingPermit.Seed;
using ConstructAI.Api.Design;
using ConstructAI.Application.BuildingPermit.Interfaces;
using ConstructAI.Application.Design.Interfaces;
using ConstructAI.Application.Design.Prompts;
using ConstructAI.Application.House3D.Interfaces;
using ConstructAI.Application.House3D.Services;
using ConstructAI.Infrastructure.BuildingPermit;
using ConstructAI.Infrastructure.BuildingPermit.Embeddings;
using ConstructAI.Infrastructure.BuildingPermit.Riksdagen;
using ConstructAI.Infrastructure.Design;
using ConstructAI.Infrastructure.House3D;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System;


var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

// Controllers
builder.Services
  .AddControllers()
  .AddJsonOptions(o =>
  {
      o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
  });

// Swagger / OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS – tillåt Vite frontend
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// HttpClient for Gemini Imagen
builder.Services.AddHttpClient("Gemini", client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
});

// DI
builder.Services.AddSingleton<PromptBuilder>();
builder.Services.AddScoped<IImageGenerationService, GeminiImageService>();
builder.Services.AddSingleton<IConceptStore, InMemoryConceptStore>();

// NEW: Infrastructure (DbContext, PostgreSQL, osv)
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddDbContext<ConstructAIDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
});

builder.Services.AddSingleton<IImageStore, CloudinaryImageStore>();
builder.Services.AddHttpClient<IFloorPlanGenerationService, ClaudeFloorPlanService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(300); // Claude floor-plan generation can take 3-5 min
});

builder.Services.AddHttpClient<I3DModelGenerationService, Claude3DModelService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
});

// House3D pipeline services
builder.Services.AddMemoryCache();

// Named HttpClient for Cloudinary image fetching (30s timeout per image)
builder.Services.AddHttpClient("Cloudinary", client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});

// Named HttpClient for Anthropic step 1 (image analysis → prompt)
builder.Services.AddHttpClient("Anthropic3DPrompt", client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
});

// Named HttpClient for Anthropic step 2 (prompt → Three.js scene)
builder.Services.AddHttpClient("Anthropic3D", client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
});

builder.Services.AddSingleton<ICloudinaryImageService, CloudinaryImageService>();
builder.Services.AddSingleton<IClaude3DPromptService, Claude3DPromptAnalysisService>();
builder.Services.AddSingleton<IClaude3DGenerationService, Claude3DGenerationService>();
builder.Services.AddSingleton<IGeometryBuilderService, GeometryBuilderService>();

// Building Permit Chatbot — RAG-pipeline för bygglov och detaljplaner
builder.Services.AddHttpClient("AnthropicChatBot", client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
});

// Voyage AI embeddings — singleton eftersom HTTP-sessionen är kostsam att skapa
builder.Services.AddHttpClient("Voyage", client =>
{
    var baseUrl = (builder.Configuration["Voyage:BaseUrl"] ?? "https://api.voyageai.com")
        .TrimEnd('/') + "/";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(
        builder.Configuration.GetValue<int>("Voyage:TimeoutSeconds", 30));
});

builder.Services.AddScoped<IBuildingPermitChatProvider, ClaudeBuildingPermitProvider>();
builder.Services.AddSingleton<IEmbeddingProvider, VoyageEmbeddingProvider>();
builder.Services.AddScoped<IKnowledgeRepository, KnowledgeRepository>();
builder.Services.AddScoped<IBuildingPermitService, BuildingPermitService>();
builder.Services.AddScoped<BuildingPermitSeeder>();

// Riksdagen lagkälla — hämtar SFS-lagtext från riksdagen.se
builder.Services.AddHttpClient("Riksdagen", client =>
{
    var baseUrl = (builder.Configuration["Riksdagen:BaseUrl"] ?? "https://data.riksdagen.se")
        .TrimEnd('/');
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(
        builder.Configuration.GetValue<int>("Riksdagen:TimeoutSeconds", 60));
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.DefaultRequestHeaders.Add("User-Agent", "ConstructAI/1.0");
});

builder.Services.AddScoped<ILawSourceProvider, RiksdagenLawSourceProvider>();
builder.Services.AddScoped<LawIngestionService>();

// House3D schema-validering — laddar schemat en gång vid startup
var schemaPath = Path.Combine(builder.Environment.ContentRootPath, "Schemas", "house-3d-model.schema.json");
var schemaJson = await File.ReadAllTextAsync(schemaPath);
builder.Services.AddSingleton<IHouseSpecValidator>(new JsonSchemaHouseSpecValidator(schemaJson));

var app = builder.Build();

// Startup seed — körs om BuildingPermitChatbot:SeedOnStartup är true
if (builder.Configuration.GetValue<bool>("BuildingPermitChatbot:SeedOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var seeder = scope.ServiceProvider.GetRequiredService<BuildingPermitSeeder>();
    await seeder.SeedAsync(force: false);
}

app.UseCors("Frontend");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Controllers endpoints
app.MapControllers();

// Root – för test i webbläsare
app.MapGet("/", () => "API is running. Go to /swagger");

// Health endpoint – används av frontend
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    service = "ConstructAI.Api",
    time = DateTime.UtcNow
}));

app.Run();
