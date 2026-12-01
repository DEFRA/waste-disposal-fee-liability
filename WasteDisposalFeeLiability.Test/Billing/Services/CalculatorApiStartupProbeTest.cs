using System.Net;
using Microsoft.AspNetCore.HeaderPropagation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WasteDisposalFeeLiability.Billing.Clients;
using WasteDisposalFeeLiability.Billing.Config;
using WasteDisposalFeeLiability.Billing.Services;
using WasteDisposalFeeLiability.Organisations.Clients;
using WasteDisposalFeeLiability.Organisations.Config;
using WasteDisposalFeeLiability.Organisations.Models;

namespace WasteDisposalFeeLiability.Test.Billing.Services;

public class CalculatorApiStartupProbeTest
{
    private readonly IEprCalculatorApiClient mockEprCalculatorApiClient = Substitute.For<IEprCalculatorApiClient>();
    private readonly IEprCommonDataApiClient mockEprCommonDataApiClient = Substitute.For<IEprCommonDataApiClient>();
    private readonly FakeLogger<CalculatorApiStartupProbe> fakeLogger = new();
    private readonly CalculatorApiStartupProbe probe;

    public CalculatorApiStartupProbeTest()
    {
        mockEprCommonDataApiClient
            .GetBillingOrganisations(null, null, Arg.Any<CancellationToken>())
            .Returns([]);

        probe = new CalculatorApiStartupProbe(
            mockEprCalculatorApiClient,
            mockEprCommonDataApiClient,
            fakeLogger,
            TimeSpan.FromSeconds(1),
            new HeaderPropagationValues());
    }

    [Fact]
    public async Task ProbeAsync_ReachesBothApisThroughHeaderPropagationOutsideAnHttpRequest()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var requestedHosts = new List<string>();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.Configure<EprCalculatorApiSettings>(settings => settings.BaseUrl = "https://calculator-api.test");
        services.Configure<EprCommonDataApiSettings>(settings => settings.BaseUrl = "https://common-data-api.test");
        services.AddHeaderPropagation(options => options.Headers.Add("x-cdp-request-id"));
        services
            .AddHttpClient<IEprCalculatorApiClient, EprCalculatorApiClient>()
            .AddHeaderPropagation()
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(request =>
            {
                requestedHosts.Add(request.RequestUri!.Host);
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }));
        services
            .AddHttpClient<IEprCommonDataApiClient, EprCommonDataApiClient>()
            .AddHeaderPropagation()
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(request =>
            {
                requestedHosts.Add(request.RequestUri!.Host);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"organisationsDetails":[]}""", System.Text.Encoding.UTF8, "application/json"),
                };
            }));
        await using var serviceProvider = services.BuildServiceProvider();

        var realClientProbe = new CalculatorApiStartupProbe(
            serviceProvider.GetRequiredService<IEprCalculatorApiClient>(),
            serviceProvider.GetRequiredService<IEprCommonDataApiClient>(),
            fakeLogger,
            TimeSpan.Zero,
            serviceProvider.GetRequiredService<HeaderPropagationValues>());

        await realClientProbe.ProbeAsync(cancellationToken);

        Assert.Equal(["calculator-api.test", "common-data-api.test"], requestedHosts);
        Assert.Collection(
            fakeLogger.LoggedMessages,
            message => Assert.Contains("correctly reported no billing file", message),
            message => Assert.Contains("returned 0 billing organisations", message));
    }

    [Fact]
    public async Task ProbeAsync_WhenCalculatorApiReportsFileNotFound_LogsInformationAndDoesNotThrow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        mockEprCalculatorApiClient
            .DownloadBillingFile(-1, Arg.Any<CancellationToken>())
            .ThrowsAsync(new FileNotFoundException());

        await probe.ProbeAsync(cancellationToken);

        AssertLogged("correctly reported no billing file");
    }

    [Fact]
    public async Task ExecuteAsync_WaitsForStartupDelayThenRunsProbe()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        mockEprCalculatorApiClient
            .DownloadBillingFile(-1, Arg.Any<CancellationToken>())
            .ThrowsAsync(new FileNotFoundException());

        await probe.StartAsync(cancellationToken);
        await probe.ExecuteTask!;

        AssertLogged("correctly reported no billing file");
    }

    [Fact]
    public async Task ProbeAsync_WhenCallFails_LogsInformationAndDoesNotThrow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        mockEprCalculatorApiClient
            .DownloadBillingFile(-1, Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("unauthorized"));

        await probe.ProbeAsync(cancellationToken);

        AssertLogged("Calculator API startup check failed");
    }

    [Fact]
    public async Task ProbeAsync_WhenCalculatorApiUnexpectedlyReturnsContent_DisposesStreamAndLogsInformation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var innerStream = new MemoryStream("{}"u8.ToArray());

        mockEprCalculatorApiClient
            .DownloadBillingFile(-1, Arg.Any<CancellationToken>())
            .Returns(new BillingFileDownload(innerStream, "application/json", "billing.json"));

        await probe.ProbeAsync(cancellationToken);

        AssertLogged("unexpectedly a billing file was returned");
        Assert.False(innerStream.CanRead, "the response stream should have been disposed");
    }

    [Fact]
    public async Task ProbeAsync_PassesProbeRunIdAndCancellationTokenThrough()
    {
        using var cancellationTokenSource = new CancellationTokenSource();

        mockEprCalculatorApiClient
            .DownloadBillingFile(-1, cancellationTokenSource.Token)
            .ThrowsAsync(new FileNotFoundException());

        await probe.ProbeAsync(cancellationTokenSource.Token);

        await mockEprCalculatorApiClient.Received(1).DownloadBillingFile(-1, cancellationTokenSource.Token);
    }

    [Fact]
    public async Task ProbeAsync_WhenCommonDataApiReturnsOrganisations_LogsTheCount()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var organisation = new OrganisationDetails
        {
            OrganisationId = "1",
            OrganisationName = null,
            OrganisationTradingName = null,
            FinancialYear = "2025-26",
            ApprovedDate = DateTime.UtcNow,
            CompaniesHouseNumber = null,
            HomeNationCode = null,
            ServiceOfNoticeAddrLine1 = null,
            ServiceOfNoticeAddrLine2 = null,
            ServiceOfNoticeAddrCity = null,
            ServiceOfNoticeAddrCounty = null,
            ServiceOfNoticeAddrCountry = null,
            ServiceOfNoticeAddrPostcode = null,
            ServiceOfNoticeAddrPhoneNumber = null,
            SoleTraderFirstName = null,
            SoleTraderLastName = null,
            SoleTraderPhoneNumber = null,
            SoleTraderEmail = null,
            PrimaryContactPersonFirstName = null,
            PrimaryContactPersonLastName = null,
            PrimaryContactPersonPhoneNumber = null,
            PrimaryContactPersonEmail = null,
        };

        mockEprCommonDataApiClient
            .GetBillingOrganisations(null, null, Arg.Any<CancellationToken>())
            .Returns([organisation, organisation with { OrganisationId = "2" }]);

        await probe.ProbeAsync(cancellationToken);

        AssertLogged("common-data-api returned 2 billing organisations");
    }

    [Fact]
    public async Task ProbeAsync_WhenCommonDataApiCallFails_LogsInformationAndStillProbesCalculatorApi()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        mockEprCommonDataApiClient
            .GetBillingOrganisations(null, null, Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("proxy tunnel failed"));

        await probe.ProbeAsync(cancellationToken);

        AssertLogged("Common Data API startup check failed");
        Assert.Contains(fakeLogger.LoggedMessages, message => message.Contains("proxy tunnel failed"));
        await mockEprCalculatorApiClient.Received(1).DownloadBillingFile(-1, cancellationToken);
    }

    private void AssertLogged(string expectedMessage)
    {
        Assert.All(fakeLogger.LoggedLevels, level => Assert.Equal(LogLevel.Information, level));
        Assert.Contains(fakeLogger.LoggedMessages, message => message.Contains(expectedMessage));
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    private sealed class FakeLogger<T> : ILogger<T>
    {
        public List<LogLevel> LoggedLevels { get; } = [];

        public List<string> LoggedMessages { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            LoggedLevels.Add(logLevel);
            LoggedMessages.Add(formatter(state, exception));
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new();

            public void Dispose()
            {
            }
        }
    }
}
