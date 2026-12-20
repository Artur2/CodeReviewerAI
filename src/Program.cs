using System;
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
using CodeReviewerAI.Plugins;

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

        services.AddKernel()
            .Plugins
            .AddFromType<ProjectStructurePlugin>("RustAnalyzer")
            .AddFromType<ReportingPlugin>("Reporting");

        await using var serviceProvider = services.BuildServiceProvider();

        var auditService = serviceProvider.GetRequiredService<AuditService>();
        await auditService.RunAuditAsync();
    }
}