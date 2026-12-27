using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Pricing.Application.CommissionRules;
using Marina.Modules.Pricing.Application.DiscountPrograms;
using Marina.Modules.Pricing.Application.Durations;
using Marina.Modules.Pricing.Application.PriceListItems;
using Marina.Modules.Pricing.Application.RevenueShareRules;
using Marina.Modules.Pricing.Application.ServiceCategories;
using Marina.Modules.Pricing.Application.ServiceItemPrices;
using Marina.Modules.Pricing.Application.ServiceItems;
using Marina.Modules.Pricing.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Pricing.Endpoints;

internal static class PricingEndpoints
{
    public static IEndpointRouteBuilder MapPricingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var pricingView = PermissionPolicies.For("pricing.view");
        var pricingManage = PermissionPolicies.For("pricing.manage");

        MapDurations(endpoints, pricingView, pricingManage);
        MapServiceCategories(endpoints, pricingView, pricingManage);
        MapServiceItems(endpoints, pricingView, pricingManage);
        MapServiceItemPrices(endpoints, pricingView, pricingManage);
        MapPriceListItems(endpoints, pricingView, pricingManage);
        MapCommissionRules(endpoints, pricingView, pricingManage);
        MapRevenueShareRules(endpoints, pricingView, pricingManage);
        MapDiscountPrograms(endpoints, pricingView, pricingManage);

        return endpoints;
    }

    private static void MapDurations(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/durations").WithTags("Durations");

        group.MapGet("/", async (bool? isActive, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetDurationsQuery(isActive), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetDurations");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetDurationByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetDurationById");

        group.MapPost("/", async (CreateDurationRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateDurationCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/durations/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateDuration");

        group.MapPut("/{id:int}", async (int id, UpdateDurationRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new UpdateDurationCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("UpdateDuration");
    }

    private static void MapServiceCategories(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/service-categories").WithTags("ServiceCategories");

        group.MapGet("/", async (IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetServiceCategoriesQuery(), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetServiceCategories");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetServiceCategoryByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetServiceCategoryById");

        group.MapPost("/", async (CreateServiceCategoryRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateServiceCategoryCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/service-categories/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateServiceCategory");

        group.MapPut("/{id:int}", async (int id, UpdateServiceCategoryRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new UpdateServiceCategoryCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("UpdateServiceCategory");
    }

    private static void MapServiceItems(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/service-items").WithTags("ServiceItems");

        group.MapGet("/", async (int? page, int? pageSize, int? categoryId, int? departmentId, byte? itemKind, bool? isActive, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetServiceItemsQuery(page, pageSize, categoryId, departmentId, itemKind, isActive), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetServiceItems");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetServiceItemByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetServiceItemById");

        group.MapPost("/", async (CreateServiceItemRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateServiceItemCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/service-items/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateServiceItem");

        group.MapPut("/{id:int}", async (int id, UpdateServiceItemRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new UpdateServiceItemCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("UpdateServiceItem");
    }

    private static void MapServiceItemPrices(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/service-item-prices").WithTags("ServiceItemPrices");

        group.MapGet("/", async (int? page, int? pageSize, int? serviceItemId, int? durationId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetServiceItemPricesQuery(page, pageSize, serviceItemId, durationId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetServiceItemPrices");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetServiceItemPriceByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetServiceItemPriceById");

        group.MapPost("/", async (CreateServiceItemPriceRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateServiceItemPriceCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/service-item-prices/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateServiceItemPrice");

        group.MapPut("/{id:int}", async (int id, UpdateServiceItemPriceRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new UpdateServiceItemPriceCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("UpdateServiceItemPrice");
    }

    private static void MapPriceListItems(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/price-list-items").WithTags("PriceListItems");

        group.MapGet("/", async (int? page, int? pageSize, int? assetTypeId, int? assetId, int? durationId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetPriceListItemsQuery(page, pageSize, assetTypeId, assetId, durationId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetPriceListItems");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetPriceListItemByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetPriceListItemById");

        group.MapPost("/", async (CreatePriceListItemRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreatePriceListItemCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/price-list-items/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreatePriceListItem");

        group.MapPut("/{id:int}", async (int id, UpdatePriceListItemRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new UpdatePriceListItemCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("UpdatePriceListItem");
    }

    private static void MapCommissionRules(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/commission-rules").WithTags("CommissionRules");

        group.MapGet("/", async (int? page, int? pageSize, byte? appliesTo, int? assetTypeId, int? assetId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetCommissionRulesQuery(page, pageSize, appliesTo, assetTypeId, assetId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetCommissionRules");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetCommissionRuleByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetCommissionRuleById");

        group.MapPost("/", async (CreateCommissionRuleRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateCommissionRuleCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/commission-rules/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateCommissionRule");

        group.MapPut("/{id:int}", async (int id, UpdateCommissionRuleRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new UpdateCommissionRuleCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("UpdateCommissionRule");
    }

    private static void MapRevenueShareRules(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/revenue-share-rules").WithTags("RevenueShareRules");

        group.MapGet("/", async (int? page, int? pageSize, int? assetTypeId, int? assetId, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetRevenueShareRulesQuery(page, pageSize, assetTypeId, assetId), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetRevenueShareRules");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetRevenueShareRuleByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetRevenueShareRuleById");

        group.MapPost("/", async (CreateRevenueShareRuleRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateRevenueShareRuleCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/revenue-share-rules/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateRevenueShareRule");

        group.MapPut("/{id:int}", async (int id, UpdateRevenueShareRuleRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new UpdateRevenueShareRuleCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("UpdateRevenueShareRule");
    }

    private static void MapDiscountPrograms(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/discount-programs").WithTags("DiscountPrograms");

        group.MapGet("/", async (int? page, int? pageSize, int? customerId, int? departmentId, bool? isActive, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetDiscountProgramsQuery(page, pageSize, customerId, departmentId, isActive), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetDiscountPrograms");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
        {
            var result = await dispatcher.QueryAsync(new GetDiscountProgramByIdQuery(id), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(viewPolicy).WithName("GetDiscountProgramById");

        group.MapPost("/", async (CreateDiscountProgramRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new CreateDiscountProgramCommand(actorId, request), ct);
            return result.IsSuccess ? Results.Created($"/api/v1/discount-programs/{result.Value.Id}", result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("CreateDiscountProgram");

        group.MapPut("/{id:int}", async (int id, UpdateDiscountProgramRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
        {
            if (!EndpointResults.TryGetUserId(user, out var actorId)) return EndpointResults.Unauthorized();
            var result = await dispatcher.SendAsync(new UpdateDiscountProgramCommand(actorId, id, request), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
        }).RequireAuthorization(managePolicy).WithName("UpdateDiscountProgram");
    }
}
