using System.Data;
using System.Globalization;
using System.Reflection;
using DbUp;
using DbUp.Engine.Output;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Marina.Infrastructure.Migrations;

public interface IDatabaseMigrator
{
    /// <summary>Latest embedded tenant script version, e.g. "V013".</summary>
    string LatestTenantVersion { get; }

    Task EnsureDatabaseExistsAsync(string databaseName, CancellationToken ct = default);

    Task MigrateCatalogAsync(CancellationToken ct = default);

    Task MigrateTenantAsync(string tenantConnectionString, CancellationToken ct = default);
}

public sealed class DatabaseMigrator(
    IOptions<DatabaseOptions> options,
    ILogger<DatabaseMigrator> logger) : IDatabaseMigrator
{
    private const string CatalogPrefix = "db.catalog.";
    private const string TenantPrefix = "db.tenant.";

    private readonly DatabaseOptions _options = options.Value;

    public string LatestTenantVersion
    {
        get
        {
            var lastName = GetScriptNames(TenantPrefix).Last();
            var file = lastName[TenantPrefix.Length..];
            var marker = file.IndexOf("__", StringComparison.Ordinal);
            return marker > 0 ? file[..marker] : Path.GetFileNameWithoutExtension(file);
        }
    }

    public async Task EnsureDatabaseExistsAsync(string databaseName, CancellationToken ct = default)
    {
        var validatedName = SqlIdentifier.Validate(databaseName);
        var masterConnectionString = _options.BuildConnectionString("master");

        await using var connection = new SqlConnection(masterConnectionString);
        await connection.OpenAsync(ct);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            IF DB_ID(@name) IS NULL
            BEGIN
                DECLARE @sql nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(@name);
                EXEC sp_executesql @sql;
            END
            """;
        command.CommandTimeout = _options.CommandTimeoutSeconds;
        command.Parameters.Add(new SqlParameter("@name", SqlDbType.NVarChar, 128) { Value = validatedName });

        await command.ExecuteNonQueryAsync(ct);
        logger.LogInformation("Database {DatabaseName} is present.", validatedName);
    }

    public Task MigrateCatalogAsync(CancellationToken ct = default)
    {
        var connectionString = _options.BuildConnectionString(_options.CatalogDatabase);
        return Task.Run(
            () => RunMigrations(connectionString, CatalogPrefix, "catalog", ct),
            ct);
    }

    public Task MigrateTenantAsync(string tenantConnectionString, CancellationToken ct = default)
    {
        return Task.Run(
            () => RunMigrations(tenantConnectionString, TenantPrefix, "tenant", ct),
            ct);
    }

    private void RunMigrations(string connectionString, string resourcePrefix, string label, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var upgrader = DeployChanges.To
            .SqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(
                typeof(DatabaseMigrator).Assembly,
                scriptName => scriptName.StartsWith(resourcePrefix, StringComparison.Ordinal))
            .WithTransactionPerScript()
            .LogTo(new DbUpToSerilog(logger, label))
            .Build();

        var result = upgrader.PerformUpgrade();
        if (!result.Successful)
        {
            logger.LogError(result.Error, "Failed to apply {Label} database migrations.", label);
            throw new InvalidOperationException(
                $"Failed to apply {label} database migrations: {result.Error?.Message}",
                result.Error);
        }

        logger.LogInformation("Applied {Label} database migrations. Scripts executed: {ScriptsExecuted}.",
            label, result.Scripts.Count());
    }

    private static IEnumerable<string> GetScriptNames(string resourcePrefix)
    {
        return typeof(DatabaseMigrator).Assembly
            .GetManifestResourceNames()
            .Where(name => name.StartsWith(resourcePrefix, StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
    }

    private sealed class DbUpToSerilog(ILogger logger, string label) : IUpgradeLog
    {
        public void LogTrace(string format, params object[] args) =>
            logger.LogTrace("[DbUp:{Label}] {Message}", label, Format(format, args));

        public void LogDebug(string format, params object[] args) =>
            logger.LogDebug("[DbUp:{Label}] {Message}", label, Format(format, args));

        public void LogInformation(string format, params object[] args) =>
            logger.LogInformation("[DbUp:{Label}] {Message}", label, Format(format, args));

        public void LogWarning(string format, params object[] args) =>
            logger.LogWarning("[DbUp:{Label}] {Message}", label, Format(format, args));

        public void LogError(string format, params object[] args) =>
            logger.LogError("[DbUp:{Label}] {Message}", label, Format(format, args));

        public void LogError(Exception ex, string format, params object[] args) =>
            logger.LogError(ex, "[DbUp:{Label}] {Message}", label, Format(format, args));

        private static string Format(string format, object[] args)
        {
            try
            {
                return args is { Length: > 0 }
                    ? string.Format(CultureInfo.InvariantCulture, format, args)
                    : format;
            }
            catch (FormatException)
            {
                return format;
            }
        }
    }
}
