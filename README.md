# waste-disposal-fee-liability

FSS (Fee Support Service) billing and organisation details API, ported from the Azure-based
`epr-calculator-fss-api` onto DEFRA's CDP (Core Delivery Platform, AWS-based) C# ASP.NET backend
template.

* [Authentication](#authentication)
* [Docker Compose](#docker-compose)
* [Testing](#testing)
* [Running](#running)
* [Dependabot](#dependabot)

### Authentication

**Outbound to the EPR Calculator API (Azure).** Calculator-api only accepts Entra ID access tokens
with its `FssApiPolicy` app role. In Azure, the original service got these with its Managed Identity.
On CDP there's no Managed Identity, so this service uses AWS outbound identity federation, the same
way as `waste-disposal-fee-frontend`:

1. It gets a short-lived JWT from AWS STS (`GetWebIdentityToken`) that proves its IAM identity, with
   the audience `waste-disposal-fee-liability`.
2. It sends that JWT to Entra ID as a client assertion, in place of a client secret, and gets an
   access token for calculator-api. The app registration's federated credential trusts the JWT.
3. `EprCalculatorApiAuthHandler` attaches the access token to each request. Tokens are cached until
   they're about to expire.

Locally it uses your Azure CLI sign-in (`az login`) instead, as the original service did.

Calls are always authenticated. Locally, `EprCalculatorApi:Scope` is set to the dev calculator-api in
`appsettings.Development.json`, so you need to be signed in with `az login`. On CDP, set these per
environment:

| Setting | Value |
|---|---|
| `EprCalculatorApi__Scope` | `api://{calculator-api client ID}/.default` |
| `EntraId__TenantId` | The Entra ID tenant ID |
| `EntraId__ClientId` | This service's app registration client ID |
| `EntraId__FederatedCredentialsAudience` | Only if it differs from the default, `waste-disposal-fee-liability` |

The service won't start without the scope, tenant ID and client ID. CDP sets `AWS_REGION`, which the
STS client needs.

Outside this repo, each environment also needs:

- an Entra ID app registration with a federated credential trusting that CDP environment's AWS
  outbound identity issuer, this service's IAM role and the audience above
- calculator-api's `FssApiPolicy` app role granted to that app registration
- the calculator-api host, and `login.microsoftonline.com` unless CDP allows it already, on this
  service's proxy allowlist in `cdp-tenant-config`

**Outbound to the EPR Common Data API.** No authentication.

**Inbound.** None, as in the original service.

### Docker Compose

A Docker Compose template is in [compose.yml](compose.yml).

A local environment with:

- floci (a Localstack alternative) emulating AWS services (S3, SQS) for local development.
- This service.

```bash
docker compose up --build -d
```

A more extensive setup is available in [github.com/DEFRA/cdp-local-environment](https://github.com/DEFRA/cdp-local-environment)

### Testing

Tests run a full `WebApplication` via `WebApplicationFactory<Program>`, with external
dependencies (`IEprCalculatorApiClient`, `IEprCommonDataApiClient`)
substituted using NSubstitute - there's no external datastore to stand up for tests.

```bash
dotnet test
```

### Running

```bash
dotnet run --project WasteDisposalFeeLiability --launch-profile WasteDisposalFeeLiability
```

### SonarCloud

Example SonarCloud configuration are available in the GitHub Action workflows.

### Dependabot

[.github/dependabot.yml](.github/dependabot.yml) checks NuGet packages and GitHub Actions weekly.
Minor and patch updates are grouped into a single PR; major updates get their own PR, except
`Microsoft.AspNetCore.*` majors, which are ignored because they're upgraded alongside the .NET target
framework.


### About the licence

The Open Government Licence (OGL) was developed by the Controller of Her Majesty's Stationery Office (HMSO) to enable
information providers in the public sector to license the use and re-use of their information under a common open
licence.

It is designed to encourage use and re-use of information freely and flexibly, with only a few conditions.
