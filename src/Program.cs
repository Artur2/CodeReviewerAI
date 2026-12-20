using System;
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net.Http;
using System.Net.Security;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using CodeReviewerAI;
using CodeReviewerAI.Data;
using CodeReviewerAI.Plugins;
using Microsoft.Extensions.AI;
using Microsoft.SemanticKernel.Connectors.Qdrant;
using Microsoft.SemanticKernel.Embeddings;
using OpenAI;
using Qdrant.Client;

public class Program
{
    public static async Task Main(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<Program>()
            .AddJsonFile("config.json")
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.Configure<ProjectConfig>(configuration.GetSection("ProjectConfig"));
        services.AddTransient<ProjectStructurePlugin>();
        services.AddTransient<AuditService>();
        services.AddHttpClient(Options.DefaultName)
            .ConfigureHttpClient((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<ProjectConfig>>();
                client.Timeout = TimeSpan.FromSeconds(options.Value.HttpCallTimeout);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                SslOptions = new SslClientAuthenticationOptions
                {
                    CertificateRevocationCheckMode =
                        System.Security.Cryptography.X509Certificates.X509RevocationMode.NoCheck
                }
            });

        services.AddSingleton<IChatCompletionService>(serviceProvider =>
        {
            var config = serviceProvider.GetRequiredService<IConfiguration>();
            var options = serviceProvider.GetRequiredService<IOptions<ProjectConfig>>();
            var apiKey = config.GetValue<string>("ApiKey");
            var loggerFactory = serviceProvider.GetService<ILoggerFactory>();
            var httpClient = serviceProvider.GetRequiredService<IHttpClientFactory>().CreateClient();
#pragma warning disable SKEXP0010
            return new OpenAIChatCompletionService(modelId: options.Value.ChatCompletionModel,
                apiKey: apiKey,
                endpoint: new Uri(options.Value.ApiEndpoint), loggerFactory: loggerFactory, httpClient: httpClient);
#pragma warning restore SKEXP0010
        });

        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(serviceProvider =>
        {
            var config = serviceProvider.GetRequiredService<IConfiguration>();
            var options = serviceProvider.GetRequiredService<IOptions<ProjectConfig>>();
            var apiKey = config.GetValue<string>("ApiKey")!;
            var httpClient = serviceProvider.GetRequiredService<IHttpClientFactory>().CreateClient();

            var openAiClient = new OpenAIClient(
                new ApiKeyCredential(apiKey),
                new OpenAIClientOptions
                {
                    Endpoint = new Uri(options.Value.ApiEndpoint),
                    Transport = new HttpClientPipelineTransport(httpClient)
                });

            return openAiClient
                .GetEmbeddingClient(options.Value.EmbeddingModel)
                .AsIEmbeddingGenerator();
        });

        services.AddQdrantVectorStore(optionsProvider: sp => new QdrantVectorStoreOptions
        {
            EmbeddingGenerator = sp.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>()
        });

        services.AddTransient<ReviewSearchService>();
        services.AddSingleton(new QdrantClient("localhost", 6334));
        services.AddQdrantVectorStore();
        services.AddQdrantCollection<Guid, IssuePart>(name: "issue_parts",
            optionsProvider: sp => new QdrantCollectionOptions
            {
                EmbeddingGenerator = sp.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>()
            });

        services.AddKernel()
            .Plugins
            .AddFromType<ProjectStructurePlugin>("RustAnalyzer")
            .AddFromType<ReportingPlugin>("Reporting");

        await using var serviceProvider = services.BuildServiceProvider();

        var auditService = serviceProvider.GetRequiredService<AuditService>();
        await auditService.RunAuditAsync();
    }
}