using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.Documents.DeleteDocument;

public sealed record DeleteDocumentCommand(int ActorUserId, int DocumentId) : ICommand<bool>;

internal sealed class DeleteDocumentHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<DeleteDocumentCommand, bool>
{
    public async Task<Result<bool>> Handle(DeleteDocumentCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var title = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT Title FROM core.Documents WHERE Id = @Id",
            new { Id = command.DocumentId },
            transaction,
            cancellationToken: ct));

        if (title is null)
        {
            return Result<bool>.Failure(new Error("DOCUMENT_NOT_FOUND", "المستند غير موجود.", ErrorType.NotFound));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM core.Documents WHERE Id = @Id",
            new { Id = command.DocumentId },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Delete,
            "Document",
            command.DocumentId.ToString(CultureInfo.InvariantCulture),
            $"حذف مستند: {title}",
            ct);

        return Result<bool>.Success(true);
    }
}
