using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;
using Governance.Core;
using PriceDesk.Governed.Security;
using PriceDesk.Shared.Web;

namespace PriceDesk.Governed.Workflow;

public sealed class PriceCommands(GovernanceContext governance, DeskPrincipal principal)
{
    public async Task<GovernanceResult> SubmitAsync(ChangeRequest request, string actor, bool fromAi, CancellationToken ct)
    {
        if (fromAi)
        {
            principal.UseAssistant(actor);
        }
        else
        {
            principal.UseHuman(actor);
        }

        // The caller retains the same expiry and key when retrying a lost HTTP response.
        var result = await governance.SubmitAsync(request.Change,
            new SubmissionOptions(request.IdempotencyKey, request.ExpiresAt), ct);
        if (result.Code != RuntimeReasonCode.IdempotencyConflict && result.Action?.State == ActionState.Ready)
        {
            principal.UseHuman(actor);
            return await governance.ExecuteAsync(result.Action.ActionId, ct);
        }
        return result;
    }

    public async Task<GovernanceResult> DecideAsync(Guid id, ApprovalInput input, string actor, bool approve, CancellationToken ct)
    {
        principal.UseHuman(actor);
        var current = await governance.GetAsync(id, ct);
        if (current.Action?.ApprovalId is not { } approvalId)
        {
            return current;
        }
        var decision = approve
            ? await governance.ApproveAsync(approvalId, input.Revision, input.Reason, ct)
            : await governance.RejectAsync(approvalId, input.Revision, input.Reason, ct);
        if (decision.Code == RuntimeReasonCode.HumanApproved && decision.Action?.State == ActionState.Ready)
        {
            return await governance.ExecuteAsync(id, ct);
        }
        return decision;
    }

    public Task<GovernanceResult> ExecuteAsync(Guid id, string actor, CancellationToken ct)
    {
        principal.UseHuman(actor);
        return governance.ExecuteAsync(id, ct);
    }

    public Task<HistoryPage> HistoryAsync(Guid id, string actor, CancellationToken ct)
    {
        principal.UseHuman(actor);
        return governance.GetHistoryAsync(id, pageSize: 100, ct: ct);
    }
}
