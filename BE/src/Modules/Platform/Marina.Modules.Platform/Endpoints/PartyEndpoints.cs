using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Application.Parties.CreateParty;
using Marina.Modules.Platform.Application.Parties.GetParties;
using Marina.Modules.Platform.Application.Parties.GetPartyById;
using Marina.Modules.Platform.Application.Parties.UpdateParty;
using Marina.Modules.Platform.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Platform.Endpoints;

internal static class PartyEndpoints
{
    public static IEndpointRouteBuilder MapPartyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/parties").WithTags("Parties");
        var viewPolicy = PermissionPolicies.For("parties.view");
        var managePolicy = PermissionPolicies.For("parties.manage");

        group.MapGet("/", async (
                int? page,
                int? pageSize,
                string? search,
                byte? partyKind,
                bool? isActive,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(
                    new GetPartiesQuery(page, pageSize, search, partyKind, isActive), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetParties")
            .WithSummary("قائمة الأشخاص (أفراد/شركات) مع ترقيم صفحات وبحث وفلترة (parties.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetPartyByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetPartyById")
            .WithSummary("تفاصيل شخص (parties.view).");

        group.MapPost("/", async (
                CreatePartyRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new CreatePartyCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/parties/{result.Value.Id}", result.Value)
                    : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateParty")
            .WithSummary("إضافة شخص جديد: فرد (PartyKind=1) أو شركة (2) مع الهوية والتواصل (parties.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdatePartyRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new UpdatePartyCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateParty")
            .WithSummary("تعديل بيانات شخص أو إيقافه/تفعيله (parties.manage).");

        return endpoints;
    }
}
