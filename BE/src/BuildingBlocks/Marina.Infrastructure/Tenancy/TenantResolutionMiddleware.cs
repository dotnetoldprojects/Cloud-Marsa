using Marina.Infrastructure.Catalog;
using Marina.Infrastructure.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Marina.Infrastructure.Tenancy;

/// <summary>
/// Resolves the current tenant for every /api request:
///   tid claim (when authenticated) -> X-Tenant header -> configured default tenant (dev fallback).
/// If both claim and header exist and differ, the request is rejected with 403.
/// </summary>
public sealed class TenantResolutionMiddleware(
    RequestDelegate next,
    ILogger<TenantResolutionMiddleware> logger)
{
    public async Task InvokeAsync(
        HttpContext context,
        TenantContext tenantContext,
        ITenantCatalog catalog,
        TenantConnectionStringProtector protector,
        IOptions<DatabaseOptions> databaseOptions,
        IOptions<ProvisioningOptions> provisioningOptions,
        IOptions<TenancyOptions> tenancyOptions)
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        var claimValue = context.User.FindFirst("tid")?.Value?.Trim();
        var headerValue = context.Request.Headers["X-Tenant"].FirstOrDefault()?.Trim();

        if (!string.IsNullOrEmpty(claimValue) && !string.IsNullOrEmpty(headerValue) &&
            !string.Equals(claimValue, headerValue, StringComparison.OrdinalIgnoreCase))
        {
            await WriteProblemAsync(context, StatusCodes.Status403Forbidden, "TENANT_MISMATCH",
                "Tenant in token does not match the X-Tenant header.");
            return;
        }

        var code = !string.IsNullOrEmpty(claimValue) ? claimValue : headerValue;

        if (string.IsNullOrEmpty(code) && tenancyOptions.Value.AllowDefaultFallback)
        {
            code = provisioningOptions.Value.DefaultTenant.Code;
        }

        if (string.IsNullOrEmpty(code))
        {
            await WriteProblemAsync(context, StatusCodes.Status400BadRequest, "TENANT_REQUIRED",
                "A tenant could not be resolved for this request.");
            return;
        }

        var tenant = await catalog.GetByCodeAsync(code, context.RequestAborted);
        if (tenant is null)
        {
            await WriteProblemAsync(context, StatusCodes.Status404NotFound, "TENANT_NOT_FOUND",
                $"Tenant '{code}' was not found.");
            return;
        }

        if (tenant.Status != 1)
        {
            await WriteProblemAsync(context, StatusCodes.Status403Forbidden, "TENANT_UNAVAILABLE",
                $"Tenant '{code}' is not active.");
            return;
        }

        var connectionString = !string.IsNullOrWhiteSpace(tenant.ConnectionStringEncrypted)
            ? protector.Unprotect(tenant.ConnectionStringEncrypted)
            : databaseOptions.Value.BuildConnectionString(
                databaseOptions.Value.BuildTenantDatabaseName(tenant.Code));

        tenantContext.Set(
            tenant.Id,
            tenant.Code,
            tenant.NameAr,
            tenant.NameEn,
            tenant.TimeZoneId,
            connectionString);

        logger.LogDebug("Resolved tenant {TenantCode} ({TenantId}).", tenant.Code, tenant.Id);

        await next(context);
    }

    private static Task WriteProblemAsync(HttpContext context, int statusCode, string code, string title)
    {
        return Results.Problem(
                statusCode: statusCode,
                title: title,
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = code,
                    ["traceId"] = context.TraceIdentifier
                })
            .ExecuteAsync(context);
    }
}
