using System.Globalization;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Policy;
using PriceDesk.Shared.Catalog;

namespace PriceDesk.Governed.Policies;

public sealed class PricePolicy : IActionPolicy<PriceChange>
{
    public const int ApprovalDiscountPercent = 15;
    public static readonly ReasonCode LargeDiscount = new("prices.large-discount");
    public static readonly ReasonCode BelowCost = new("prices.below-cost");
    public static readonly ReasonCode StalePrice = new("prices.stale-version");
    public static readonly ReasonCode Allowed = new("prices.allowed");

    public ValueTask<PolicyResult> EvaluateAsync(PolicyContext<PriceChange> context, CancellationToken ct)
    {
        var values = context.Facts.Values;
        if (!values.TryGetValue(PriceFacts.CurrentPrice, out var priceText)
            || !values.TryGetValue(PriceFacts.Cost, out var costText)
            || !values.TryGetValue(PriceFacts.Version, out var versionText))
        {
            return Result(PolicyDecision.Deny, StalePrice, "Produkt již neexistuje.");
        }
        var price = long.Parse(priceText, CultureInfo.InvariantCulture);
        var cost = long.Parse(costText, CultureInfo.InvariantCulture);
        var version = long.Parse(versionText, CultureInfo.InvariantCulture);
        if (version != context.Payload.ExpectedVersion)
        {
            return Result(PolicyDecision.Deny, StalePrice, "Cena se změnila. Je nutný nový návrh nad aktuální verzí.");
        }
        if (context.Payload.NewPriceCents < cost)
        {
            return Result(PolicyDecision.Deny, BelowCost, "Cena nesmí být nižší než nákupní cena.");
        }
        if ((price - context.Payload.NewPriceCents) * 100 > price * ApprovalDiscountPercent)
        {
            return Result(PolicyDecision.RequireApproval, LargeDiscount, "Slevu nad 15 % musí schválit jiný člověk.");
        }
        return Result(PolicyDecision.Allow, Allowed, "Změna je v povoleném cenovém pásmu.");
    }

    private static ValueTask<PolicyResult> Result(PolicyDecision decision, ReasonCode code, string message)
        => ValueTask.FromResult(new PolicyResult(decision, code, message));
}
