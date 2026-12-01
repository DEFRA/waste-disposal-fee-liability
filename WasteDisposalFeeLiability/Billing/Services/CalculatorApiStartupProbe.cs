using Microsoft.AspNetCore.HeaderPropagation;
using Microsoft.Extensions.Primitives;
using WasteDisposalFeeLiability.Billing.Clients;
using WasteDisposalFeeLiability.Organisations.Clients;

namespace WasteDisposalFeeLiability.Billing.Services;

/// <summary>
/// Shortly after startup, checks the downstream APIs can be reached. It makes one authenticated call to the
/// EPR Calculator API for a run ID that can never exist, so a `FileNotFoundException` response confirms
/// connectivity and auth are working. It also fetches the billing organisations from the EPR Common Data API
/// and logs how many were returned.
/// </summary>
/// <param name="eprCalculatorApiClient">The client used to call the EPR Calculator API.</param>
/// <param name="eprCommonDataApiClient">The client used to call the EPR Common Data API.</param>
/// <param name="logger">The logger to record the checks' results on.</param>
/// <param name="startupDelay">The delay before performing the startup checks.</param>
/// <param name="headerPropagationValues">The headers the HTTP clients pass on from the current request.</param>
#pragma warning disable CA1848 // Use the LoggerMessage delegates
public class CalculatorApiStartupProbe(
    IEprCalculatorApiClient eprCalculatorApiClient,
    IEprCommonDataApiClient eprCommonDataApiClient,
    ILogger<CalculatorApiStartupProbe> logger,
    TimeSpan startupDelay,
    HeaderPropagationValues headerPropagationValues)
    : BackgroundService
{
    private const int ProbeRunId = -1;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(startupDelay, stoppingToken);

        await ProbeAsync(stoppingToken);
    }

    public async Task ProbeAsync(CancellationToken cancellationToken)
    {
        // The probe runs outside any HTTP request, so there are no headers to propagate. Without this,
        // the clients' header propagation handler throws. It's async-local, so only affects this call.
        headerPropagationValues.Headers ??= new Dictionary<string, StringValues>(StringComparer.OrdinalIgnoreCase);

        await ProbeCalculatorApiAsync(cancellationToken);
        await ProbeCommonDataApiAsync(cancellationToken);
    }

    private async Task ProbeCalculatorApiAsync(CancellationToken cancellationToken)
    {
        try
        {
            var result = await eprCalculatorApiClient.DownloadBillingFile(ProbeRunId, cancellationToken);
            await result.Content.DisposeAsync();

            logger.LogInformation("Calculator API startup check succeeded: however unexpectedly a billing file was returned for run ID {ProbeRunId}.", ProbeRunId);
        }
        catch (FileNotFoundException)
        {
            logger.LogInformation("Calculator API startup check succeeded: calculator-api authenticated the request and correctly reported no billing file for run ID {ProbeRunId}.", ProbeRunId);
        }
        catch (Exception ex)
        {
            logger.LogInformation("Calculator API startup check failed: fss-api may not be able to reach or authenticate against calculator-api - {ExceptionMessage}", ex.Message);
        }
    }

    private async Task ProbeCommonDataApiAsync(CancellationToken cancellationToken)
    {
        try
        {
            var organisations = await eprCommonDataApiClient.GetBillingOrganisations(null, null, cancellationToken);

            logger.LogInformation("Common Data API startup check succeeded: common-data-api returned {OrganisationCount} billing organisations.", organisations.Count);
        }
        catch (Exception ex)
        {
            logger.LogInformation("Common Data API startup check failed: fss-api may not be able to reach common-data-api - {ExceptionMessage}", ex.Message);
        }
    }
}
