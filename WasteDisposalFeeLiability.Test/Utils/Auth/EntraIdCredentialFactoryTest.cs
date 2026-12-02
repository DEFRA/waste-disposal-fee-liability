using Amazon.SecurityToken;
using Azure.Identity;
using Microsoft.Extensions.Options;
using NSubstitute;
using WasteDisposalFeeLiability.Utils.Auth;

namespace WasteDisposalFeeLiability.Test.Utils.Auth;

public class EntraIdCredentialFactoryTest
{
    private readonly EntraIdSettings settings = new()
    {
        TenantId = "00000000-0000-0000-0000-000000000001",
        ClientId = "00000000-0000-0000-0000-000000000002",
    };

    private int tokenProviderRequests;

    private AwsWebIdentityTokenProvider GetTokenProvider()
    {
        tokenProviderRequests++;
        return new AwsWebIdentityTokenProvider(Substitute.For<IAmazonSecurityTokenService>(), Options.Create(settings));
    }

    [Fact]
    public void Create_uses_the_azure_cli_sign_in_locally_without_creating_the_aws_token_provider()
    {
        var credential = EntraIdCredentialFactory.Create(settings, GetTokenProvider, isDevelopment: true);

        Assert.IsType<AzureCliCredential>(credential);
        Assert.Equal(0, tokenProviderRequests);
    }

    [Fact]
    public void Create_uses_the_aws_token_as_a_client_assertion_on_cdp()
    {
        var credential = EntraIdCredentialFactory.Create(settings, GetTokenProvider, isDevelopment: false);

        Assert.IsType<ClientAssertionCredential>(credential);
        Assert.Equal(1, tokenProviderRequests);
    }
}
