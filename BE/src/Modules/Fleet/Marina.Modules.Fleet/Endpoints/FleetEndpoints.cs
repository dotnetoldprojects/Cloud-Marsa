using System.Security.Claims;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Application.AssetDrivers;
using Marina.Modules.Fleet.Application.AssetMovements;
using Marina.Modules.Fleet.Application.AssetOwners;
using Marina.Modules.Fleet.Application.AssetOwnerships;
using Marina.Modules.Fleet.Application.Assets;
using Marina.Modules.Fleet.Application.AssetTypes;
using Marina.Modules.Fleet.Application.Drivers;
using Marina.Modules.Fleet.Application.DriverTypes;
using Marina.Modules.Fleet.Application.Maintenance;
using Marina.Modules.Fleet.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marina.Modules.Fleet.Endpoints;

internal static class FleetEndpoints
{
    public static IEndpointRouteBuilder MapFleetEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var assetsView = PermissionPolicies.For("assets.view");
        var assetsManage = PermissionPolicies.For("assets.manage");
        var driversView = PermissionPolicies.For("drivers.view");
        var driversManage = PermissionPolicies.For("drivers.manage");
        var maintenanceManage = PermissionPolicies.For("maintenance.manage");

        MapAssetTypes(endpoints, assetsView, assetsManage);
        MapAssets(endpoints, assetsView, assetsManage);
        MapAssetOwners(endpoints, assetsView, assetsManage);
        MapAssetOwnerships(endpoints, assetsView, assetsManage);
        MapDriverTypes(endpoints, driversView, driversManage);
        MapDrivers(endpoints, driversView, driversManage);
        MapDriverGuarantors(endpoints, driversView, driversManage);
        MapAssetDrivers(endpoints, driversView, driversManage);
        MapAssetMovements(endpoints, assetsView, maintenanceManage);
        MapMaintenanceRecords(endpoints, assetsView, maintenanceManage);

        return endpoints;
    }

    private static void MapAssetTypes(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/asset-types").WithTags("AssetTypes");

        group.MapGet("/", async (bool? isActive, int? departmentId, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetAssetTypesQuery(isActive, departmentId), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetAssetTypes")
            .WithSummary("قائمة أنواع الأصول مع فلترة حسب القسم والتفعيل (assets.view).");

        group.MapPost("/", async (
                CreateAssetTypeRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateAssetTypeCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/asset-types/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateAssetType")
            .WithSummary("إضافة نوع أصل جديد (يختار القسم والكود والاسم) (assets.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateAssetTypeRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateAssetTypeCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateAssetType")
            .WithSummary("تعديل نوع أصل (assets.manage).");
    }

    private static void MapAssets(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/assets").WithTags("Assets");

        group.MapGet("/", async (
                int? page,
                int? pageSize,
                string? search,
                int? assetTypeId,
                byte? status,
                bool? isOperated,
                int? departmentId,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(
                    new GetAssetsQuery(page, pageSize, search, assetTypeId, status, isOperated, departmentId), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetAssets")
            .WithSummary("قائمة الأصول مع بحث وفلترة (نوع/حالة/تشغيل/قسم) وترقيم صفحات (assets.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetAssetByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetAssetById")
            .WithSummary("تفاصيل أصل (assets.view).");

        group.MapPost("/", async (
                CreateAssetRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateAssetCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/assets/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateAsset")
            .WithSummary("إضافة أصل جديد (قارب/يخت/دباب) مع بياناته (assets.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateAssetRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateAssetCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateAsset")
            .WithSummary("تعديل بيانات أصل أو حالته (assets.manage).");
    }

    private static void MapAssetOwners(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/asset-owners").WithTags("AssetOwners");

        group.MapGet("/", async (int? page, int? pageSize, string? search, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetAssetOwnersQuery(page, pageSize, search), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetAssetOwners")
            .WithSummary("قائمة ملاك الأصول مع بحث في بيانات الشخص (assets.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetAssetOwnerByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetAssetOwnerById")
            .WithSummary("تفاصيل مالك أصل (assets.view).");

        group.MapPost("/", async (
                CreateAssetOwnerRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateAssetOwnerCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/asset-owners/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateAssetOwner")
            .WithSummary("تسجيل شخص موجود كمالك أصل (assets.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateAssetOwnerRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateAssetOwnerCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateAssetOwner")
            .WithSummary("تعديل ملاحظات مالك الأصل (assets.manage).");
    }

    private static void MapAssetOwnerships(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/asset-ownerships").WithTags("AssetOwnerships");

        group.MapGet("/", async (
                int? assetId,
                int? ownerId,
                bool? isActive,
                int? page,
                int? pageSize,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(
                    new GetAssetOwnershipsQuery(assetId, ownerId, isActive, page, pageSize), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetAssetOwnerships")
            .WithSummary("قائمة حصص الملكية للأصول مع فلترة (أصل/مالك/نشط) (assets.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetAssetOwnershipByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetAssetOwnershipById")
            .WithSummary("تفاصيل حصة ملكية (assets.view).");

        group.MapPost("/", async (
                CreateAssetOwnershipRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateAssetOwnershipCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/asset-ownerships/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateAssetOwnership")
            .WithSummary("إضافة حصة ملكية لأصل مع نسبة الحصة وتواريخ العقد (assets.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateAssetOwnershipRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateAssetOwnershipCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateAssetOwnership")
            .WithSummary("تعديل حصة ملكية (المالك/النسبة/التواريخ/التفعيل) (assets.manage).");
    }

    private static void MapDriverTypes(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/driver-types").WithTags("DriverTypes");

        group.MapGet("/", async (IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetDriverTypesQuery(), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetDriverTypes")
            .WithSummary("قائمة أنواع السائقين (LOCAL / EXTERNAL) (drivers.view).");

        group.MapPost("/", async (
                CreateDriverTypeRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateDriverTypeCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/driver-types/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateDriverType")
            .WithSummary("إضافة نوع سائق جديد (drivers.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateDriverTypeRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateDriverTypeCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateDriverType")
            .WithSummary("تعديل نوع سائق (drivers.manage).");
    }

    private static void MapDrivers(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/drivers").WithTags("Drivers");

        group.MapGet("/", async (
                int? page,
                int? pageSize,
                string? search,
                int? driverTypeId,
                bool? isActive,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(
                    new GetDriversQuery(page, pageSize, search, driverTypeId, isActive), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetDrivers")
            .WithSummary("قائمة السائقين مع بحث وفلترة (نوع السائق/نشط) وترقيم صفحات (drivers.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetDriverByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetDriverById")
            .WithSummary("تفاصيل سائق مع بيانات الشخص من Platform (drivers.view).");

        group.MapPost("/", async (
                CreateDriverRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateDriverCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/drivers/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateDriver")
            .WithSummary("تسجيل شخص موجود كسائق مع نوعه ورخصته ونسبة عمولته (drivers.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateDriverRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateDriverCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateDriver")
            .WithSummary("تعديل بيانات سائق (النوع/الرخصة/العمولة/التفعيل) (drivers.manage).");
    }

    private static void MapDriverGuarantors(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/drivers/{driverId:int}/guarantors").WithTags("DriverGuarantors");

        group.MapGet("/", async (int driverId, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetDriverGuarantorsQuery(driverId), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetDriverGuarantors")
            .WithSummary("قائمة ضامني السائق (drivers.view).");

        group.MapPost("/", async (
                int driverId,
                CreateDriverGuarantorRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateDriverGuarantorCommand(actorId, driverId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/drivers/{driverId}/guarantors/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateDriverGuarantor")
            .WithSummary("إضافة شخص موجود كضامن للسائق (drivers.manage).");

        group.MapDelete("/{guarantorId:int}", async (
                int driverId,
                int guarantorId,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(
                    new DeleteDriverGuarantorCommand(actorId, driverId, guarantorId), ct);
                return result.IsSuccess ? Results.NoContent() : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("DeleteDriverGuarantor")
            .WithSummary("حذف ضامن عن السائق (drivers.manage).");
    }

    private static void MapAssetDrivers(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/assets/{assetId:int}/drivers").WithTags("AssetDrivers");

        group.MapGet("/", async (int assetId, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetAssetDriversQuery(assetId), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetAssetDrivers")
            .WithSummary("قائمة السائقين المعيّنين على الأصل (drivers.view).");

        group.MapPost("/", async (
                int assetId,
                AssignAssetDriverRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new AssignAssetDriverCommand(actorId, assetId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/assets/{assetId}/drivers/{result.Value.DriverId}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("AssignAssetDriver")
            .WithSummary("تعيين سائق نشط على أصل، مع إمكانية جعله السائق الافتراضي (drivers.manage).");

        group.MapPut("/{driverId:int}", async (
                int assetId,
                int driverId,
                UpdateAssetDriverRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(
                    new UpdateAssetDriverCommand(actorId, assetId, driverId, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateAssetDriver")
            .WithSummary("تحديد/إلغاء تعيين السائق كسائق افتراضي للأصل (drivers.manage).");

        group.MapDelete("/{driverId:int}", async (
                int assetId,
                int driverId,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new RemoveAssetDriverCommand(actorId, assetId, driverId), ct);
                return result.IsSuccess ? Results.NoContent() : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("RemoveAssetDriver")
            .WithSummary("إلغاء تعيين سائق عن أصل (drivers.manage).");
    }

    private static void MapAssetMovements(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/asset-movements").WithTags("AssetMovements");

        group.MapGet("/", async (
                int? page,
                int? pageSize,
                int? assetId,
                byte? direction,
                DateTime? fromUtc,
                DateTime? toUtc,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(
                    new GetAssetMovementsQuery(page, pageSize, assetId, direction, fromUtc, toUtc), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetAssetMovements")
            .WithSummary("سجل حركة الأصول (خروج/دخول) مع فلترة بالأصل والاتجاه والفترة (assets.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetAssetMovementByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetAssetMovementById")
            .WithSummary("تفاصيل حركة أصل (assets.view).");

        group.MapPost("/", async (
                CreateAssetMovementRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateAssetMovementCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/asset-movements/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateAssetMovement")
            .WithSummary("تسجيل حركة خروج/دخول لأصل مع قراءة العداد وبيانات الشخص (maintenance.manage).");
    }

    private static void MapMaintenanceRecords(IEndpointRouteBuilder endpoints, string viewPolicy, string managePolicy)
    {
        var group = endpoints.MapGroup("/api/v1/maintenance-records").WithTags("MaintenanceRecords");

        group.MapGet("/", async (
                int? page,
                int? pageSize,
                int? assetId,
                bool? openOnly,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(
                    new GetMaintenanceRecordsQuery(page, pageSize, assetId, openOnly), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetMaintenanceRecords")
            .WithSummary("قائمة سجلات الصيانة مع فلترة بالأصل والمفتوحة فقط (assets.view).");

        group.MapGet("/{id:int}", async (int id, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = await dispatcher.QueryAsync(new GetMaintenanceRecordByIdQuery(id), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(viewPolicy)
            .WithName("GetMaintenanceRecordById")
            .WithSummary("تفاصيل سجل صيانة (assets.view).");

        group.MapPost("/", async (
                CreateMaintenanceRecordRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new CreateMaintenanceRecordCommand(actorId, request), ct);
                return result.IsSuccess
                    ? Results.Created($"/api/v1/maintenance-records/{result.Value.Id}", result.Value)
                    : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("CreateMaintenanceRecord")
            .WithSummary("تسجيل صيانة جديدة لأصل (maintenance.manage).");

        group.MapPut("/{id:int}", async (
                int id,
                UpdateMaintenanceRecordRequest request,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
            {
                if (!EndpointResults.TryGetUserId(user, out var actorId))
                {
                    return EndpointResults.Unauthorized();
                }

                var result = await dispatcher.SendAsync(new UpdateMaintenanceRecordCommand(actorId, id, request), ct);
                return result.IsSuccess ? Results.Ok(result.Value) : EndpointResults.Problem(result.Error);
            })
            .RequireAuthorization(managePolicy)
            .WithName("UpdateMaintenanceRecord")
            .WithSummary("تعديل/إغلاق سجل صيانة (maintenance.manage).");
    }
}
