using ConstructAI.Api.Services;
using ConstructAI.Api.Storage;
using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Prompt;
using ConstructAI.Infrastructure;                 // NEW
using ConstructAI.Infrastructure.Anthropic;
using ConstructAI.Infrastructure.OpenAI;
using ConstructAI.Infrastructure.Persistence;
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

// HttpClient for OpenAI
builder.Services.AddHttpClient("OpenAI", client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
});

// DI
builder.Services.AddSingleton<PromptBuilder>();
builder.Services.AddScoped<IImageGenerationService, OpenAiImageService>();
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
