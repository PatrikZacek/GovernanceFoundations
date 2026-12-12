using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;
using PriceDesk.Shared.Web;

namespace PriceDesk.Governed.Workflow;

public static class PriceReplies
{
    public static IResult From(GovernanceResult result)
    {
        var code = result.Code;
        var message = code == RuntimeReasonCode.SelfApprovalForbidden ? "Vlastní návrh ani návrh AI jednající za tebe schválit nemůžeš. Přepni na druhého člověka."
            : code == RuntimeReasonCode.IdempotencyConflict ? "Tento klíč už patří jinému návrhu. Původní návrh nebyl změněn."
            : code == RuntimeReasonCode.ConcurrencyConflict ? "Návrh se mezitím změnil. Obnov seznam."
            : result.Action?.State switch
            {
                ActionState.Succeeded => "Cena byla změněna a ověřena proti katalogu i potvrzení zápisu.",
                ActionState.AwaitingApproval => "Cena se zatím nemění. Návrh čeká na nezávislé schválení.",
                ActionState.Rejected => "Návrh byl zamítnut. Cena se nezměnila.",
                ActionState.Denied => "Návrh neprošel pravidly. Důvod najdeš u návrhu a v jeho historii.",
                ActionState.Expired => "Platnost návrhu nebo schválení vypršela. Vytvoř nový návrh.",
                ActionState.Superseded => "Podkladová data se změnila. Vytvoř nový návrh nad aktuální cenou.",
                ActionState.OutcomeUnknown or ActionState.Executing => "Výsledek zatím není potvrzen. Neopakuj zápis naslepo; při startu host provede recovery.",
                _ => "Výsledek operace: " + code.Value
            };
        var error = code == RuntimeReasonCode.SelfApprovalForbidden || code == RuntimeReasonCode.IdempotencyConflict
            || code == RuntimeReasonCode.ConcurrencyConflict || result.Action is null;
        return Results.Json(new DeskReply(code.Value, message, result.Action), statusCode: error ? 409 : 200);
    }
}
