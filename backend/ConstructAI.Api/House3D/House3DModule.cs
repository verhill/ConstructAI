using ConstructAI.Application.House3D.Interfaces;
using ConstructAI.Application.House3D.Services;
using ConstructAI.Infrastructure.House3D;

namespace ConstructAI.Api.House3D;

// House3D-modulen: deterministisk 3D-pipeline via /api/house3d/generate
public static class House3DModule
{
    public static IServiceCollection AddHouse3DModule(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        // Named HttpClient for Cloudinary image fetching (30s timeout per image)
        services.AddHttpClient("Cloudinary", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        // Named HttpClient for Anthropic step 1 (image analysis → prompt)
        services.AddHttpClient("Anthropic3DPrompt", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(120);
        });

        // Named HttpClient for Anthropic step 2 (prompt → Three.js scene)
        services.AddHttpClient("Anthropic3D", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(120);
        });

        services.AddSingleton<ICloudinaryImageService, CloudinaryImageService>();
        services.AddSingleton<IClaude3DPromptService, Claude3DPromptAnalysisService>();
        services.AddSingleton<IClaude3DGenerationService, Claude3DGenerationService>();
        services.AddSingleton<IGeometryBuilderService, GeometryBuilderService>();

        // House3D schema-validering — laddar schemat en gång vid startup
        var schemaPath = Path.Combine(environment.ContentRootPath, "Schemas", "house-3d-model.schema.json");
        var schemaJson = File.ReadAllText(schemaPath);
        services.AddSingleton<IHouseSpecValidator>(new JsonSchemaHouseSpecValidator(schemaJson));

        return services;
    }
}
