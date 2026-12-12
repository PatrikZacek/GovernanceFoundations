using System.Text.Json;
using Governance.Abstractions.Enums;
using Governance.Core.Model;
using Governance.Persistence.Sqlite.Storage;
using Microsoft.EntityFrameworkCore;
using PriceDesk.Shared.Catalog;
using PriceDesk.Shared.Web;

namespace PriceDesk.Governed.Workflow;

/// <summary>A local app read projection. IGovernanceStore deliberately exposes no list-all endpoint.</summary>
public sealed class PriceRequestQuery(RuntimeDbFactory factory)
{
    public async Task<IReadOnlyList<PriceRequestView>> ListAsync(CancellationToken ct)
    {
        await using var database = factory.CreateDbContext();
        var rows = await database.Actions.AsNoTracking()
            .Where(action => action.TenantId == DeskIdentity.Tenant && action.ActionTypeId == GovernedApplication.ActionType)
            .ToListAsync(ct);
        var results = new List<PriceRequestView>();
        // SQLite cannot order DateTimeOffset natively. This small local app sorts its tenant projection in memory.
        foreach (var row in rows.OrderByDescending(action => action.SubmittedAt).Take(100))
        {
            var evaluation = await database.PolicyEvaluations.AsNoTracking()
                .Where(item => item.TenantId == row.TenantId && item.ActionId == row.ActionId)
                .OrderByDescending(item => item.Sequence).FirstOrDefaultAsync(ct);
            var message = evaluation is null ? null : await database.PolicyResults.AsNoTracking()
                .Where(item => item.EvaluationId == evaluation.Id && item.TenantId == row.TenantId)
                .Select(item => item.SafeMessage).FirstOrDefaultAsync(ct);
            var approval = row.ApprovalId is null ? null : await database.ApprovalRequests.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == row.ApprovalId && item.TenantId == row.TenantId, ct);
            results.Add(new PriceRequestView(row.ActionId, row.State, row.Revision, row.Code.Value,
                JsonSerializer.Deserialize<PriceChange>(row.PayloadJson, GovernanceJson.Options)!,
                row.ProposerId, row.OnBehalfOfPrincipalId, row.SubmittedAt, approval?.Deadline, message));
        }
        return results;
    }
}

public sealed record PriceRequestView(Guid ActionId, ActionState State, long Revision, string Code, PriceChange Change,
    string Proposer, string? OnBehalfOf, DateTimeOffset SubmittedAt, DateTimeOffset? ApprovalDeadline, string? PolicyMessage);
