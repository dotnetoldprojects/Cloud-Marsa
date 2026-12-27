using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Application.DocumentTypes;
using Marina.Modules.Platform.Application.TaxRates;
using Marina.Modules.Platform.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Platform.Endpoints;

internal static class ReferenceDataEndpoints
{
    public static IEndpointRouteBuilder MapReferenceDataEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var managePolicy = PermissionPolicies.For("settings.manage");

        var documentTypes = endpoints.MapGroup("/api/v1/document-types").WithTags("DocumentTypes");

        documentTypes.MapGet("/", async (IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetDocumentTypesQuery(), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization()
            .WithName("GetDocumentTypes")
            .WithSummary("أنواع المستندات (هل النوع يتطلب تاريخ انتهاء؟).");

        documentTypes.MapPost("/", async (
                CreateDocumentTypeRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new CreateDocumentTypeCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/document-types/{result.Value.Id}", result.Value)
                    : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateDocumentType")
            .WithSummary("إضافة نوع مستند جديد (settings.manage).");

        documentTypes.MapPut("/{id:int}", async (
                int id,
                UpdateDocumentTypeRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new UpdateDocumentTypeCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateDocumentType")
            .WithSummary("تعديل نوع مستند (settings.manage).");

        var taxRates = endpoints.MapGroup("/api/v1/tax-rates").WithTags("TaxRates");

        taxRates.MapGet("/", async (IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetTaxRatesQuery(), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization()
            .WithName("GetTaxRates")
            .WithSummary("فئات الضريبة (S/Z/E).");

        taxRates.MapPost("/", async (
                CreateTaxRateRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new CreateTaxRateCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/tax-rates/{result.Value.Id}", result.Value)
                    : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateTaxRate")
            .WithSummary("إضافة فئة ضريبة جديدة (settings.manage).");

        taxRates.MapPut("/{id:int}", async (
                int id,
                UpdateTaxRateRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!PlatformResults.TryGetUserId(user, out var actorId))
                {
                    return PlatformResults.UnauthorizedProblem();
                }

                var result = await dispatcher.SendAsync(new UpdateTaxRateCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : PlatformResults.ToProblem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateTaxRate")
            .WithSummary("تعديل فئة ضريبة (settings.manage).");

        return endpoints;
    }
}
