using ConstructAI.Api.BuildingPermit;
using ConstructAI.Api.BuildingPermit.Seed;
using ConstructAI.Api.Design;
using ConstructAI.Api.House3D;
using ConstructAI.Infrastructure;
using ConstructAI.Infrastructure.Persistence;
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

// Domänmoduler – varje modul registrerar sina egna tjänster
builder.Services.AddDesignModule(builder.Configuration);
builder.Services.AddHouse3DModule(builder.Configuration, builder.Environment);
builder.Services.AddBuildingPermitModule(builder.Configuration);

// NEW: Infrastructure (DbContext, PostgreSQL, osv)
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddDbContext<ConstructAIDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
});

// House3D pipeline services
builder.Services.AddMemoryCache();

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
