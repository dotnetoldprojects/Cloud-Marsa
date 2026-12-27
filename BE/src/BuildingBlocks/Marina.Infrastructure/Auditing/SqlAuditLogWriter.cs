using Dapper;
using Marina.Application.Abstractions;

namespace Marina.Infrastructure.Auditing;

internal sealed class SqlAuditLogWriter(IUnitOfWork unitOfWork) : IAuditLogWriter
{
    private const string InsertSql = """
        INSERT INTO sec.AuditLog (UserId, Action, EntityName, EntityId, Summary)
        VALUES (@UserId, @Action, @EntityName, @EntityId, @Summary)
        """;

    public async Task WriteAsync(
        int? userId,
        byte action,
        string entityName,
        string entityId,
        string summary,
        CancellationToken ct = default)
    {
        await unitOfWork.Connection.ExecuteAsync(new CommandDefinition(
            InsertSql,
            new
            {
                UserId = userId,
                Action = action,
                EntityName = entityName,
                EntityId = entityId,
                Summary = summary
            },
            unitOfWork.Transaction,
            cancellationToken: ct));
    }
}
