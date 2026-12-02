using Amazon.SecurityToken;
using Amazon.SecurityToken.Model;
using Microsoft.Extensions.Options;
using NSubstitute;
using WasteDisposalFeeLiability.Utils.Auth;

namespace WasteDisposalFeeLiability.Test.Utils.Auth;

public class AwsWebIdentityTokenProviderTest
{
    private readonly IAmazonSecurityTokenService securityTokenService = Substitute.For<IAmazonSecurityTokenService>();

    [Fact]
    public async Task GetTokenAsync_requests_a_short_lived_token_for_the_federated_credential_audience()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        GetWebIdentityTokenRequest? sentRequest = null;
        securityTokenService
            .GetWebIdentityTokenAsync(Arg.Do<GetWebIdentityTokenRequest>(request => sentRequest = request), Arg.Any<CancellationToken>())
            .Returns(new GetWebIdentityTokenResponse { WebIdentityToken = "aws-web-identity-token" });

        var provider = new AwsWebIdentityTokenProvider(
            securityTokenService,
            Options.Create(new EntraIdSettings { FederatedCredentialsAudience = "test-audience" }));

        var token = await provider.GetTokenAsync(cancellationToken);

        Assert.Equal("aws-web-identity-token", token);
        await securityTokenService.Received(1).GetWebIdentityTokenAsync(Arg.Any<GetWebIdentityTokenRequest>(), cancellationToken);
        Assert.NotNull(sentRequest);
        Assert.Equal(["test-audience"], sentRequest.Audience);
        Assert.Equal("RS256", sentRequest.SigningAlgorithm);
        Assert.Equal(300, sentRequest.DurationSeconds);
    }
}
