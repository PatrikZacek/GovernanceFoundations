using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using PriceDesk.Shared.Catalog;

namespace PriceDesk.Governed.Policies;

public sealed class PriceValidator : IActionValidator<PriceChange>
{
    public ValidationResult<PriceChange> Validate(PriceChange payload) => payload.IsValid
        ? new ValidationResult<PriceChange>(true, payload.Normalize(), "product/" + payload.ProductId.Trim(), payload.ExpectedVersion)
        : new ValidationResult<PriceChange>(false, null, "", 0);
}
