using PriceDesk.Shared.Catalog;

namespace PriceDesk.Shared.Web;

public sealed record ChangeRequest(PriceChange Change, string IdempotencyKey, DateTimeOffset ExpiresAt)
{
    public bool IsValid => Change is not null && Change.IsValid
        && !string.IsNullOrWhiteSpace(IdempotencyKey) && IdempotencyKey.Length <= 80
        && ExpiresAt > DateTimeOffset.UtcNow && ExpiresAt <= DateTimeOffset.UtcNow.AddDays(1);
}

public sealed record DeskReply(string Code, string Message, object? Action = null);
public sealed record ApprovalInput(long Revision, string Reason);
public sealed record AiInput(string Prompt);
