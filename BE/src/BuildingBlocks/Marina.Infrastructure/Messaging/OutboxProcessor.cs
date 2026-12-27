using Dapper;
using Marina.Application.Abstractions;
using Marina.Infrastructure.Catalog;
using Marina.Infrastructure.Security;
using Marina.Infrastructure.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Marina.Infrastructure.Messaging;

internal sealed class OutboxProcessor(
    IServiceScopeFactory scopeFactory,
    ITenantCatalog catalog,
    TenantConnectionStringProtector protector,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessAllTenantsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "OutboxProcessor iteration failed.");
            }

            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
    }

    private async Task ProcessAllTenantsAsync(CancellationToken ct)
    {
        var tenants = await catalog.ListTenantsAsync(ct);
        foreach (var tenant in tenants.Where(t => t.Status == 1 && !string.IsNullOrWhiteSpace(t.ConnectionStringEncrypted)))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var tenantContext = scope.ServiceProvider.GetRequiredService<TenantContext>();
                var connectionString = protector.Unprotect(tenant.ConnectionStringEncrypted!);
                tenantContext.Set(tenant.Id, tenant.Code, tenant.NameAr, tenant.NameEn, tenant.TimeZoneId, connectionString);

                var connectionFactory = scope.ServiceProvider.GetRequiredService<IDbConnectionFactory>();
                await using var connection = await connectionFactory.OpenAsync(ct);

                var pending = (await connection.QueryAsync<(long Id, string EventType)>(new CommandDefinition(
                    """
                    SELECT TOP (20) Id, EventType
                    FROM core.OutboxMessages
                    WHERE ProcessedAt IS NULL
                      AND (NextAttemptAt IS NULL OR NextAttemptAt <= SYSUTCDATETIME())
                    ORDER BY Id
                    """,
                    cancellationToken: ct))).AsList();

                foreach (var msg in pending)
                {
                    // Dispatch hook: mark processed cleanly
                    await connection.ExecuteAsync(new CommandDefinition(
                        "UPDATE core.OutboxMessages SET ProcessedAt = SYSUTCDATETIME(), Attempts = Attempts + 1 WHERE Id = @Id",
                        new { msg.Id }, cancellationToken: ct));

                    logger.LogDebug("Processed outbox message {MessageId} ({EventType}) for tenant {TenantCode}.",
                        msg.Id, msg.EventType, tenant.Code);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Outbox processing failed for tenant {TenantCode}.", tenant.Code);
            }
        }
    }
}
