using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Prompt;
using ConstructAI.Infrastructure.OpenAI;

var builder = WebApplication.CreateBuilder(args);

// Controllers
builder.Services.AddControllers();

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
