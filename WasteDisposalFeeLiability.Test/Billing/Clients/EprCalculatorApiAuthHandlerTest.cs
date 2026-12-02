using System.Net;
using Azure.Core;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WasteDisposalFeeLiability.Billing.Clients;
using WasteDisposalFeeLiability.Billing.Config;

namespace WasteDisposalFeeLiability.Test.Billing.Clients;

public class EprCalculatorApiAuthHandlerTest
{
    private const string Scope = "api://calculator-api/.default";

    private readonly TokenCredential credential = Substitute.For<TokenCredential>();

    [Fact]
    public async Task SendAsync_attaches_bearer_token_for_the_calculator_api_scope()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        string[]? requestedScopes = null;
        credential
            .GetTokenAsync(Arg.Do<TokenRequestContext>(context => requestedScopes = context.Scopes), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("access-token", DateTimeOffset.UtcNow.AddHours(1)));

        HttpRequestMessage? sentRequest = null;
        using var invoker = CreateInvoker(request =>
        {
            sentRequest = request;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://calculator-api.test/v1/downloadBillingJson/1");
        using var response = await invoker.SendAsync(request, cancellationToken);

        Assert.NotNull(sentRequest);
        Assert.Equal("Bearer", sentRequest.Headers.Authorization?.Scheme);
        Assert.Equal("access-token", sentRequest.Headers.Authorization?.Parameter);
        await credential.Received(1).GetTokenAsync(Arg.Any<TokenRequestContext>(), cancellationToken);
        Assert.NotNull(requestedScopes);
        Assert.Equal([Scope], requestedScopes);
    }

    [Fact]
    public async Task SendAsync_does_not_send_the_request_when_no_token_can_be_obtained()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        credential
            .GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("no token"));

        var requestSent = false;
        using var invoker = CreateInvoker(_ =>
        {
            requestSent = true;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://calculator-api.test/v1/downloadBillingJson/1");

        await Assert.ThrowsAsync<InvalidOperationException>(() => invoker.SendAsync(request, cancellationToken));
        Assert.False(requestSent);
    }

    private HttpMessageInvoker CreateInvoker(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var settings = Options.Create(new EprCalculatorApiSettings { BaseUrl = "https://calculator-api.test", Scope = Scope });

        return new HttpMessageInvoker(new EprCalculatorApiAuthHandler(credential, settings)
        {
            InnerHandler = new StubHandler(respond),
        });
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
