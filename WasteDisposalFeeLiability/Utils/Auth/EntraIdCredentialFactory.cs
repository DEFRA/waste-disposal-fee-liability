using Azure.Core;
using Azure.Identity;

namespace WasteDisposalFeeLiability.Utils.Auth;

public static class EntraIdCredentialFactory
{
    /// <summary>
    /// Creates the credential used to get Entra ID access tokens for APIs hosted in Azure.
    /// </summary>
    /// <remarks>
    /// On CDP, the service proves who it is with a token from AWS STS, which the app registration's
    /// federated credential trusts. There's no AWS identity locally, so local development uses the
    /// developer's Azure CLI sign-in (<c>az login</c>), as the original Azure service did.
    /// Both credentials make their requests with <see cref="HttpClient"/>, which on CDP goes through
    /// the proxy set in the HTTPS_PROXY environment variable.
    /// </remarks>
    /// <param name="settings">The app registration to authenticate as.</param>
    /// <param name="getTokenProvider">
    /// Gets the provider of the AWS STS token used as the client assertion. Only called on CDP, as
    /// there's no AWS identity or region locally.
    /// </param>
    /// <param name="isDevelopment">Whether the service is running locally.</param>
    /// <returns>A credential that caches access tokens and refreshes them when needed.</returns>
    public static TokenCredential Create(
        EntraIdSettings settings,
        Func<AwsWebIdentityTokenProvider> getTokenProvider,
        bool isDevelopment)
    {
        if (isDevelopment)
        {
            return new AzureCliCredential();
        }

        return new ClientAssertionCredential(settings.TenantId, settings.ClientId, getTokenProvider().GetTokenAsync);
    }
}
