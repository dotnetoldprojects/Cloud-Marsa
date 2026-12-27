namespace Marina.Application.Abstractions;

/// <summary>Audit action codes stored in sec.AuditLog.Action (1..7).</summary>
public static class AuditActions
{
    public const byte Create = 1;
    public const byte Update = 2;
    public const byte Delete = 3;
    public const byte Cancel = 4;
    public const byte Approve = 5;
    public const byte Login = 6;
    public const byte Other = 7;
}

/// <summary>Naming convention for dynamic permission policies ("Permission:&lt;code&gt;").</summary>
public static class PermissionPolicies
{
    public const string Prefix = "Permission:";

    public static string For(string permission) => Prefix + permission;
}

/// <summary>
/// Writes a row into sec.AuditLog using the current unit of work (inside the command's transaction).
/// </summary>
public interface IAuditLogWriter
{
    Task WriteAsync(
        int? userId,
        byte action,
        string entityName,
        string entityId,
        string summary,
        CancellationToken ct = default);
}

/// <summary>
/// Allocates gapless document numbers from core.DocumentSequences inside the active Unit of Work transaction.
/// </summary>
public interface IDocumentSequenceService
{
    Task<(int Number, string? Prefix)> NextAsync(string docType, CancellationToken ct = default);
}

/// <summary>
/// Enqueues an integration event into core.OutboxMessages inside the active Unit of Work transaction.
/// </summary>
public interface IOutboxWriter
{
    Task EnqueueAsync(
        string eventType,
        string? aggregateType,
        string? aggregateId,
        object payload,
        CancellationToken ct = default);
}

/// <summary>
/// Resolves the allowed department IDs (sec.UserDepartments) for the current authenticated user.
/// </summary>
public interface IDataScope
{
    Task<IReadOnlyList<int>> GetAllowedDepartmentIdsAsync(int userId, CancellationToken ct = default);
}
