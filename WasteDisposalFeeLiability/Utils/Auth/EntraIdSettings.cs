namespace WasteDisposalFeeLiability.Utils.Auth;

/// <summary>
/// The Entra ID app registration this service authenticates as when it calls APIs hosted in Azure.
/// </summary>
public class EntraIdSettings
{
    public const string SectionName = "EntraId";

    /// <summary>The Entra ID tenant that holds the app registration.</summary>
    public string TenantId { get; set; } = string.Empty;

    /// <summary>The client ID of this service's app registration.</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>
    /// The audience to request from AWS STS, which must match the federated credential on the app
    /// registration. CDP's default is the service name.
    /// </summary>
    public string FederatedCredentialsAudience { get; set; } = "waste-disposal-fee-liability";
}
