using System.Net.Http.Headers;
using Azure.Core;
using Microsoft.Extensions.Options;
using WasteDisposalFeeLiability.Billing.Config;

namespace WasteDisposalFeeLiability.Billing.Clients;

/// <summary>
/// Attaches an Entra ID bearer token to outgoing requests to the EPR Calculator API, which only accepts
/// callers with its FssApiPolicy app role.
/// </summary>
/// <param name="credential">The credential used to get access tokens. It caches them until they're about to expire.</param>
/// <param name="eprCalculatorApiSettings">Settings containing the scope to request a token for.</param>
public class EprCalculatorApiAuthHandler(
    TokenCredential credential,
    IOptions<EprCalculatorApiSettings> eprCalculatorApiSettings)
    : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var tokenRequestContext = new TokenRequestContext([eprCalculatorApiSettings.Value.Scope]);
        var token = await credential.GetTokenAsync(tokenRequestContext, cancellationToken);

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);

        return await base.SendAsync(request, cancellationToken);
    }
}
