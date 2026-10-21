using ConstructAI.Application.Design.Interfaces;
using ConstructAI.Application.Design.Prompts;
using ConstructAI.Infrastructure.Design;

namespace ConstructAI.Api.Design;

// Designmodulen: konceptbild (Gemini), planlösning och 3D via /api/design
public static class DesignModule
{
    public static IServiceCollection AddDesignModule(this IServiceCollection services, IConfiguration configuration)
    {
        // HttpClient for Gemini Imagen
        services.AddHttpClient("Gemini", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(120);
        });

        // DI
        services.AddSingleton<PromptBuilder>();
        services.AddScoped<IImageGenerationService, GeminiImageService>();
        services.AddSingleton<IConceptStore, InMemoryConceptStore>();

        services.AddSingleton<IImageStore, CloudinaryImageStore>();
        services.AddHttpClient<IFloorPlanGenerationService, ClaudeFloorPlanService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(300); // Claude floor-plan generation can take 3-5 min
        });

        services.AddHttpClient<I3DModelGenerationService, Claude3DModelService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(120);
        });

        return services;
    }
}
