using System.ComponentModel.DataAnnotations;

namespace WasteDisposalFeeLiability.Billing.Config;

public class EprCalculatorApiSettings
{
    public const string SectionName = "EprCalculatorApi";

    [Required]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// The Entra ID scope to request access tokens for, e.g. api://{calculator-api-client-id}/.default.
    /// </summary>
    [Required]
    public string Scope { get; set; } = string.Empty;
}
