using Marina.Api.OpenApi;
using Marina.Application.Abstractions;
using Marina.Infrastructure;
using Marina.Infrastructure.Tenancy;
using Marina.Modules.Crm;
using Marina.Modules.Finance;
using Marina.Modules.Fleet;
using Marina.Modules.Hr;
using Marina.Modules.Identity;
using Marina.Modules.Identity.Web;
using Marina.Modules.Operations;
using Marina.Modules.Platform;
using Marina.Modules.Pricing;
using Marina.Modules.Procurement;
using Marina.Modules.Reporting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File(
            Path.Combine(context.HostingEnvironment.ContentRootPath, "logs", "marina-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 30));

    // Building blocks + tenancy + migrations
    builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

    // Modules (each registers its handlers, validators and endpoints)
    builder.Services.AddIdentityModule(builder.Configuration);
    builder.Services.AddPlatformModule();
    builder.Services.AddHrModule();
    builder.Services.AddCrmModule();
    builder.Services.AddProcurementModule();
    builder.Services.AddFleetModule();
    builder.Services.AddPricingModule();
    builder.Services.AddOperationsModule();
    builder.Services.AddFinanceModule();
    builder.Services.AddReportingModule();

    builder.Services.AddProblemDetails();
    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
        {
            var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
            if (origins is { Length: > 0 })
            {
                policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
            }
            else
            {
                policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
            }
        });
    });
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddFixedWindowLimiter("auth", o =>
        {
            o.PermitLimit = 10;
            o.Window = TimeSpan.FromMinutes(1);
            o.QueueLimit = 0;
        });
    });
    builder.Services.AddOpenApi(options =>
        options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

    var app = builder.Build();

    // Create the catalog + default tenant databases (and apply migrations/seeds) when missing.
    await ProvisionOnStartupAsync(app);

    app.UseExceptionHandler();
    app.UseStatusCodePages();

    app.UseSerilogRequestLogging();

    // The Blazor WASM bundle is published to ./app by the deploy workflow.
    // Serve it from the site root so the SPA and the API share one origin.
    var frontendRoot = Path.Combine(app.Environment.ContentRootPath, "app");
    var frontendIndex = Path.Combine(frontendRoot, "index.html");
    var hasFrontend = File.Exists(frontendIndex);
    if (hasFrontend)
    {
        var frontendFiles = new PhysicalFileProvider(frontendRoot);
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = frontendFiles });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = frontendFiles,
            ServeUnknownFileTypes = true,
            DefaultContentType = "application/octet-stream",
            OnPrepareResponse = ctx =>
            {
                // Never let CDNs/browsers cache the service worker, shell, or runtime config.
                var name = ctx.File.Name;
                if (name.Equals("service-worker.js", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("index.html", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
                }
                else if (ctx.Context.Request.Path.StartsWithSegments("/_framework"))
                {
                    ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                }
            }
        });
    }

    app.UseCors();
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseMiddleware<TenantResolutionMiddleware>();
    app.UseMiddleware<SessionValidationMiddleware>();
    app.UseMiddleware<MustChangePasswordMiddleware>();
    app.UseAuthorization();

    // Health endpoints
    app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
    app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = registration => registration.Tags.Contains("ready") });

    // OpenAPI + Scalar UI
    app.MapOpenApi();
    app.MapScalarApiReference();

    // System endpoint to verify tenant resolution end to end
    app.MapGet("/api/v1/context", (ITenantContext tenant) => Results.Ok(new
        {
            tenant.TenantId,
            tenant.Code,
            tenant.NameAr,
            tenant.NameEn,
            tenant.TimeZoneId
        }))
        .WithName("GetCurrentTenantContext")
        .WithTags("System")
        .WithSummary("Shows the resolved tenant for the current request.")
        .RequireAuthorization();

    // Module endpoints
    app.MapPlatformEndpoints();
    app.MapIdentityEndpoints();
    app.MapHrEndpoints();
    app.MapCrmEndpoints();
    app.MapProcurementEndpoints();
    app.MapFleetEndpoints();
    app.MapPricingEndpoints();
    app.MapFinanceEndpoints();
    app.MapOperationsEndpoints();
    app.MapReportingEndpoints();

    if (hasFrontend)
    {
        // Old /app/... links -> site root.
        app.MapGet("/app", () => Results.Redirect("/"));
        app.MapGet("/app/{**path}", (string? path) =>
            Results.Redirect(string.IsNullOrWhiteSpace(path) ? "/" : $"/{path.TrimStart('/')}"));

        // SPA fallback for client-side Blazor routes (keep API/health/docs 404s intact).
        app.MapFallback(async context =>
        {
            if (context.Request.Path.StartsWithSegments("/api")
                || context.Request.Path.StartsWithSegments("/health")
                || context.Request.Path.StartsWithSegments("/openapi")
                || context.Request.Path.StartsWithSegments("/scalar"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers.CacheControl = "no-cache";
            await context.Response.SendFileAsync(frontendIndex);
        });
    }

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Marina.Api terminated unexpectedly during startup.");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

static async Task ProvisionOnStartupAsync(WebApplication app)
{
    var provisioning = app.Services.GetRequiredService<IOptions<ProvisioningOptions>>().Value;
    if (!provisioning.Enabled || !provisioning.RunOnStartup)
    {
        app.Logger.LogInformation("Startup provisioning is disabled.");
        return;
    }

    const int maxAttempts = 3;
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var provisioner = scope.ServiceProvider.GetRequiredService<ITenantProvisioner>();
            var tenant = await provisioner.EnsureDefaultTenantAsync();

            app.Logger.LogInformation(
                "Database bootstrap complete. Tenant={TenantCode}, SchemaVersion={SchemaVersion}, Created={Created}",
                tenant.Code, tenant.SchemaVersion, tenant.Created);
            return;
        }
        catch (Exception ex) when (attempt < maxAttempts)
        {
            app.Logger.LogWarning(ex,
                "Database bootstrap attempt {Attempt} failed. Retrying in 2 seconds...", attempt);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }
}
