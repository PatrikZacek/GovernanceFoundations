using Microsoft.AspNetCore.Http;

namespace PriceDesk.Shared.Web;

/// <summary>Local demo identity selection; replace with real authentication before deployment.</summary>
public static class DeskIdentity
{
    public const string Header = "X-PriceDesk-Actor";
    public const string Tenant = "local-shop";
    public const string RecoveryWorker = "recovery-worker";

    public static string? Read(HttpContext context) => context.Request.Headers[Header].ToString() switch
    {
        "alice" => "alice",
        "bob" => "bob",
        _ => null
    };
}
