using ConstructAI.Api.BuildingPermit.Seed;
using ConstructAI.Application.BuildingPermit.Interfaces;
using ConstructAI.Application.BuildingPermit.Services;
using ConstructAI.Infrastructure.BuildingPermit;
using ConstructAI.Infrastructure.BuildingPermit.Embeddings;
using ConstructAI.Infrastructure.BuildingPermit.Riksdagen;

namespace ConstructAI.Api.BuildingPermit;

// Bygglovsmodulen: RAG-chatbot och kunskapsadmin via /api/buildingpermit och /api/knowledge
public static class BuildingPermitModule
{
    public static IServiceCollection AddBuildingPermitModule(this IServiceCollection services, IConfiguration configuration)
    {
        // Building Permit Chatbot — RAG-pipeline för bygglov och detaljplaner
        services.AddHttpClient("AnthropicChatBot", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(60);
        });

        // Voyage AI embeddings — singleton eftersom HTTP-sessionen är kostsam att skapa
        services.AddHttpClient("Voyage", client =>
        {
            var baseUrl = (configuration["Voyage:BaseUrl"] ?? "https://api.voyageai.com")
                .TrimEnd('/') + "/";
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(
                configuration.GetValue<int>("Voyage:TimeoutSeconds", 30));
        });

        services.AddScoped<IBuildingPermitChatProvider, ClaudeBuildingPermitProvider>();
        services.AddSingleton<IEmbeddingProvider, VoyageEmbeddingProvider>();
        services.AddScoped<IKnowledgeRepository, KnowledgeRepository>();
        services.AddScoped<IBuildingPermitService, BuildingPermitService>();
        services.AddScoped<BuildingPermitSeeder>();

        // Riksdagen lagkälla — hämtar SFS-lagtext från riksdagen.se
        services.AddHttpClient("Riksdagen", client =>
        {
            var baseUrl = (configuration["Riksdagen:BaseUrl"] ?? "https://data.riksdagen.se")
                .TrimEnd('/');
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(
                configuration.GetValue<int>("Riksdagen:TimeoutSeconds", 60));
            client.DefaultRequestHeaders.Add("Accept", "application/json");
            client.DefaultRequestHeaders.Add("User-Agent", "ConstructAI/1.0");
        });

        services.AddScoped<ILawSourceProvider, RiksdagenLawSourceProvider>();
        services.AddScoped<LawIngestionService>();

        return services;
    }
}
