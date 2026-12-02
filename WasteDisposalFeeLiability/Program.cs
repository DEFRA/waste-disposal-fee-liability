using Microsoft.AspNetCore.HeaderPropagation;
using WasteDisposalFeeLiability.Billing.Clients;
using WasteDisposalFeeLiability.Billing.Config;
using WasteDisposalFeeLiability.Billing.Endpoints;
using WasteDisposalFeeLiability.Billing.Services;
using WasteDisposalFeeLiability.Organisations.Clients;
using WasteDisposalFeeLiability.Organisations.Config;
using WasteDisposalFeeLiability.Organisations.Endpoints;
using Amazon.SecurityToken;
using Azure.Core;
using Microsoft.Extensions.Options;
using WasteDisposalFeeLiability.Utils;
using WasteDisposalFeeLiability.Utils.Auth;
using WasteDisposalFeeLiability.Utils.Http;
using WasteDisposalFeeLiability.Utils.HealthChecks;
using System.Diagnostics.CodeAnalysis;
using WasteDisposalFeeLiability.Utils.Logging;
using Serilog;

var app = BuildApp(args);
await app.RunAsync();

[ExcludeFromCodeCoverage]
static WebApplication BuildApp(string[] args)
{
    var builder = WebApplication.CreateBuilder(args);

    ConfigureHost(builder);
    ConfigureServices(builder);

    var app = builder.Build();

    ConfigureMiddleware(app);
    ConfigureEndpoints(app);

    return app;
}

[ExcludeFromCodeCoverage]
static void ConfigureHost(WebApplicationBuilder builder)
{
    builder.Host.UseSerilog(CdpLogging.Configuration);
}

[ExcludeFromCodeCoverage]
static void ConfigureServices(WebApplicationBuilder builder)
{
    var services = builder.Services;
    var configuration = builder.Configuration;

    // Trust material must be loaded before anything creates outbound connections.
    services.LoadCustomTrustStoreFromEnvironment();

    services.AddProblemDetails();
    services.AddValidation();

    services.AddHttpContextAccessor();

    ConfigureHeaderPropagation(services, configuration);
    ConfigureHttpClients(services, configuration, builder.Environment);
    ConfigureBilling(services, configuration);
    ConfigureOrganisations(services, configuration);

    services.AddHealthChecks();
}

[ExcludeFromCodeCoverage]
static void ConfigureHeaderPropagation(IServiceCollection services, IConfiguration configuration)
{
    var traceHeader = configuration.GetValue<string>("TraceHeader");

    services.AddHeaderPropagation(options =>
    {
        if (!string.IsNullOrWhiteSpace(traceHeader))
        {
            options.Headers.Add(traceHeader);
        }
    });
}

[ExcludeFromCodeCoverage]
static void ConfigureHttpClients(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
{
    services.AddTransient<ProxyHttpMessageHandler>();

    ConfigureEntraId(services, configuration, environment);
    services.AddTransient<EprCalculatorApiAuthHandler>();
    services
        .AddHttpClientWithTracing<IEprCalculatorApiClient, EprCalculatorApiClient>()
        .AddHttpMessageHandler<EprCalculatorApiAuthHandler>();

    // The common data API doesn't require authentication
    services.AddHttpClientWithTracing<IEprCommonDataApiClient, EprCommonDataApiClient>();
}

[ExcludeFromCodeCoverage]
static void ConfigureEntraId(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
{
    var entraIdOptions = services
        .AddOptions<EntraIdSettings>()
        .Bind(configuration.GetSection(EntraIdSettings.SectionName));

    // Locally the Azure CLI sign-in is used, which needs none of these
    if (!environment.IsDevelopment())
    {
        entraIdOptions
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.TenantId)
                    && !string.IsNullOrWhiteSpace(settings.ClientId)
                    && !string.IsNullOrWhiteSpace(settings.FederatedCredentialsAudience),
                "EntraId:TenantId, EntraId:ClientId and EntraId:FederatedCredentialsAudience are required.")
            .ValidateOnStart();
    }

    // Uses the service's task role, and the region from AWS_REGION
    services.AddSingleton<IAmazonSecurityTokenService>(_ => new AmazonSecurityTokenServiceClient());
    services.AddSingleton<AwsWebIdentityTokenProvider>();
    services.AddSingleton<TokenCredential>(serviceProvider => EntraIdCredentialFactory.Create(
        serviceProvider.GetRequiredService<IOptions<EntraIdSettings>>().Value,
        serviceProvider.GetRequiredService<AwsWebIdentityTokenProvider>,
        environment.IsDevelopment()));
}

[ExcludeFromCodeCoverage]
static void ConfigureBilling(IServiceCollection services, IConfiguration configuration)
{
    services
        .AddOptions<EprCalculatorApiSettings>()
        .Bind(configuration.GetRequiredSection(EprCalculatorApiSettings.SectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();

    services.AddHostedService(serviceProvider => new CalculatorApiStartupProbe(
        serviceProvider.GetRequiredService<IEprCalculatorApiClient>(),
        serviceProvider.GetRequiredService<IEprCommonDataApiClient>(),
        serviceProvider.GetRequiredService<ILogger<CalculatorApiStartupProbe>>(),
        TimeSpan.FromSeconds(60),
        serviceProvider.GetRequiredService<HeaderPropagationValues>()));
}

[ExcludeFromCodeCoverage]
static void ConfigureOrganisations(IServiceCollection services, IConfiguration configuration)
{
    services
        .AddOptions<EprCommonDataApiSettings>()
        .Bind(configuration.GetRequiredSection(EprCommonDataApiSettings.SectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();
}

[ExcludeFromCodeCoverage]
static void ConfigureMiddleware(WebApplication app)
{
    app.UseSerilogRequestLogging();

    app.UseHeaderPropagation();
}

[ExcludeFromCodeCoverage]
static void ConfigureEndpoints(WebApplication app)
{
    app.MapHealthChecks("/health", HealthCheckOptionsBuilder.Build());

    app.MapBillingEndpoints();
    app.MapOrganisationsEndpoints();
}
