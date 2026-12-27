using System.Data;
using Dapper;
using Marina.Application.Abstractions;

namespace Marina.Infrastructure.Messaging;

internal sealed class SqlDocumentSequenceService(IUnitOfWork unitOfWork) : IDocumentSequenceService
{
    private sealed record SequenceRow(long AllocatedValue, string? Prefix);

    public async Task<(int Number, string? Prefix)> NextAsync(string docType, CancellationToken ct = default)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction
            ?? throw new InvalidOperationException("Document sequence allocation requires an active transaction.");

        var row = await connection.QuerySingleOrDefaultAsync<SequenceRow>(new CommandDefinition(
            """
            DECLARE @Allocated bigint;
            DECLARE @Prefix nvarchar(20);

            UPDATE core.DocumentSequences WITH (UPDLOCK, HOLDLOCK)
            SET @Allocated = NextValue,
                @Prefix = Prefix,
                NextValue = NextValue + 1,
                UpdatedAt = SYSUTCDATETIME()
            WHERE DocType = @DocType;

            IF @Allocated IS NOT NULL
                SELECT @Allocated AS AllocatedValue, @Prefix AS Prefix;
            """,
            new { DocType = docType },
            transaction,
            commandType: CommandType.Text,
            cancellationToken: ct));

        if (row is null)
        {
            throw new InvalidOperationException($"Document sequence '{docType}' is not configured in core.DocumentSequences.");
        }

        return (checked((int)row.AllocatedValue), row.Prefix);
    }
}
