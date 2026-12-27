using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Application.Documents.CreateDocument;
using Marina.Modules.Platform.Application.Documents.DeleteDocument;
using Marina.Modules.Platform.Application.Documents.GetDocumentById;
using Marina.Modules.Platform.Application.Documents.GetDocuments;
using Marina.Modules.Platform.Application.Documents.UpdateDocument;
using Marina.Modules.Platform.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Platform.Endpoints;

internal static class DocumentEndpoints
{
    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/documents").WithTags("Documents");
        var viewPolicy = PermissionPolicies.For("documents.view");
        var managePolicy = PermissionPolicies.For("documents.manage");

        group.MapGet("/", async (
                int? page,
                int? pageSize,
                int? partyId,
                int? assetId,
                int? expenseId,
                int? contractId,
                int? documentTypeId,
                DateTime? expiringBefore,
                string? search,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(
                    new GetDocumentsQuery(
                        page, pageSize, partyId, assetId, expenseId, contractId, documentTypeId, expiringBefore, search),
                    ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetDocuments")
            .WithSummary("قائمة المستندات مع فلاتر (شخص/أصل/مصروف/عقد/نوع/تاريخ انتهاء) وبحث وترقيم صفحات (documents.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetDocumentByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetDocumentById")
            .WithSummary("تفاصيل مستند (documents.view).");

        group.MapPost("/", async (
                CreateDocumentRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new CreateDocumentCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/documents/{result.Value.Id}", result.Value)
                    : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateDocument")
            .WithSummary("تسجيل مستند مرتبط بجهة واحدة فقط (شخص/أصل/مصروف/عقد) مع بياناته الوصفية (documents.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateDocumentRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new UpdateDocumentCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateDocument")
            .WithSummary("تعديل بيانات مستند (documents.manage).");

        group.MapDelete("/{id:int}", async (
                int id,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new DeleteDocumentCommand(actorId, id), ct);
                return result.IsSuccess ? Results.NoContent() : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("DeleteDocument")
            .WithSummary("حذف مستند (documents.manage).");

        return endpoints;
    }
}
