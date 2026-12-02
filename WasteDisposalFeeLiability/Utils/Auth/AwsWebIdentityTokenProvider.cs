using Amazon.SecurityToken;
using Amazon.SecurityToken.Model;
using Microsoft.Extensions.Options;

namespace WasteDisposalFeeLiability.Utils.Auth;

/// <summary>
/// Gets a short-lived JWT from AWS STS that proves this service's IAM identity (AWS outbound identity
/// federation). Entra ID accepts it as a client assertion, through the app registration's federated
/// credential, instead of a client secret.
/// </summary>
/// <param name="securityTokenService">The AWS STS client, using the service's task role.</param>
/// <param name="entraIdSettings">Settings containing the audience the federated credential expects.</param>
public class AwsWebIdentityTokenProvider(
    IAmazonSecurityTokenService securityTokenService,
    IOptions<EntraIdSettings> entraIdSettings)
{
    // Entra ID only checks the assertion when it issues an access token, so it needn't last long
    private const int TokenLifetimeSeconds = 300;

    public async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        var response = await securityTokenService.GetWebIdentityTokenAsync(
            new GetWebIdentityTokenRequest
            {
                Audience = [entraIdSettings.Value.FederatedCredentialsAudience],
                SigningAlgorithm = "RS256",
                DurationSeconds = TokenLifetimeSeconds,
            },
            cancellationToken);

        return response.WebIdentityToken;
    }
}
