using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Conciliator.Application.Common;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Engine;
using Conciliator.Domain.Engine.Strategies;
using Conciliator.Domain.Engine.Transformations;
using Conciliator.Infrastructure.Auth;
using Conciliator.Infrastructure.BlobStorage;
using Conciliator.Infrastructure.CosmosDb;
using Conciliator.Infrastructure.CosmosDb.Repositories;
using Conciliator.Infrastructure.FileProcessing;
using Conciliator.Infrastructure.QueueStorage;

namespace Conciliator.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Cosmos DB
        services.Configure<CosmosDbSettings>(options =>
        {
            options.Endpoint = configuration["CosmosDb:Endpoint"] ?? "https://localhost:8081";
            options.Key = configuration["CosmosDb:Key"] ?? string.Empty;
            options.DatabaseId = configuration["CosmosDb:DatabaseId"] ?? "Conciliator";
        });

        services.AddSingleton(sp =>
        {
            var endpoint = configuration["CosmosDb:Endpoint"] ?? "https://localhost:8081";
            var key = configuration["CosmosDb:Key"] ?? string.Empty;
            var options = new CosmosClientOptions
            {
                SerializerOptions = new CosmosSerializationOptions
                {
                    PropertyNamingPolicy = CosmosPropertyNamingPolicy.CamelCase
                },
                HttpClientFactory = () => new HttpClient(new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                }),
                ConnectionMode = ConnectionMode.Gateway,
                RequestTimeout = TimeSpan.FromSeconds(30),
                MaxRetryAttemptsOnRateLimitedRequests = 12,
                MaxRetryWaitTimeOnRateLimitedRequests = TimeSpan.FromMinutes(2),
                LimitToEndpoint = true,
            };
            return new CosmosClient(endpoint, key, options);
        });

        services.AddSingleton<CosmosDbContext>();

        // Blob Storage
        services.AddSingleton(_ =>
        {
            var connectionString = configuration["BlobStorage:ConnectionString"]
                ?? configuration["AzureWebJobsStorage"]
                ?? "UseDevelopmentStorage=true";
            return new BlobServiceClient(connectionString);
        });

        // Queue Storage
        services.AddSingleton(_ =>
        {
            var connectionString = configuration["QueueStorage:ConnectionString"]
                ?? configuration["AzureWebJobsStorage"]
                ?? "UseDevelopmentStorage=true";
            return new QueueServiceClient(connectionString);
        });

        // Repositories
        services.AddScoped<IJobRepository, JobRepository>();
        services.AddScoped<IMatchRepository, MatchRepository>();
        services.AddScoped<IRuleRepository, RuleRepository>();
        services.AddScoped<IFileRepository, FileRepository>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ITenantUserRepository, TenantUserRepository>();
        services.AddScoped<IUsageRepository, UsageRepository>();

        // Auth & Tenant Context
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

        // Metering
        services.AddScoped<Metering.UsageMeteringService>();

        // Billing
        services.AddScoped<Billing.StripeBillingService>();

        // Notifications (webhooks + email)
        services.AddSingleton<Notifications.EventNotificationService>();
        services.AddSingleton<Notifications.ChatNotificationService>();

        // Audit
        services.AddScoped<Audit.AuditService>();

        // API Keys
        services.AddScoped<Auth.ApiKeyService>();

        // Services
        services.AddScoped<IBlobStorageService, BlobStorageService>();
        services.AddScoped<IQueueService, QueueService>();
        services.AddScoped<IFileStreamParser, FileStreamParser>();

        // Domain Engine
        services.AddSingleton<IMatchingStrategyFactory, MatchingStrategyFactory>();
        services.AddSingleton<ITransformationEngine, TransformationEngine>();
        services.AddScoped<IReconciliationEngine, ReconciliationEngine>();

        // MediatR
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining<Conciliator.Application.Interfaces.IJobRepository>();
        });

        // Initialize Cosmos DB on startup
        services.AddHostedService<CosmosDbInitializerHostedService>();

        return services;
    }
}

internal class CosmosDbInitializerHostedService : Microsoft.Extensions.Hosting.IHostedService
{
    private readonly CosmosDbContext _context;

    public CosmosDbInitializerHostedService(CosmosDbContext context)
    {
        _context = context;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        await _context.InitializeAsync();
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
