using ConstructAI.Api.Services;
using ConstructAI.Api.Storage;
using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Prompt;
using ConstructAI.Infrastructure;
using ConstructAI.Infrastructure.Anthropic;
using ConstructAI.Infrastructure.Gemini;
using ConstructAI.Infrastructure.Persistence;
using ConstructAI.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using System;


var builder = WebApplication.CreateBuilder(args);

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



var app = builder.Build();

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
