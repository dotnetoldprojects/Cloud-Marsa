using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;
using Microsoft.Data.SqlClient;

namespace Marina.Modules.Platform.Application.Documents.UpdateDocument;

public sealed record UpdateDocumentCommand(int ActorUserId, int DocumentId, UpdateDocumentRequest Request) : ICommand<DocumentDto>;

internal sealed class UpdateDocumentHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog)
    : ICommandHandler<UpdateDocumentCommand, DocumentDto>
{
    private const string UpdateSql = """
        UPDATE core.Documents
        SET PartyId = @PartyId,
            AssetId = @AssetId,
            ExpenseId = @ExpenseId,
            ContractId = @ContractId,
            DocumentTypeId = @DocumentTypeId,
            Title = @Title,
            StoragePath = @StoragePath,
            ContentType = @ContentType,
            SizeBytes = @SizeBytes,
            Sha256 = CONVERT(binary(32), @Sha256, 2),
            IssuedOn = @IssuedOn,
            ExpiresOn = @ExpiresOn,
            Notes = @Notes
        WHERE Id = @Id
        """;

    public async Task<Result<DocumentDto>> Handle(UpdateDocumentCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var current = await PlatformData.LoadDocumentAsync(connection, transaction, command.DocumentId, ct);
        if (current is null)
        {
            return Result<DocumentDto>.Failure(new Error("DOCUMENT_NOT_FOUND", "المستند غير موجود.", ErrorType.NotFound));
        }

        var validation = await PlatformData.ValidateDocumentAsync(
            connection,
            transaction,
            new DocumentInput(
                request.PartyId,
                request.AssetId,
                request.ExpenseId,
                request.ContractId,
                request.DocumentTypeId,
                request.Title,
                request.StoragePath,
                request.ContentType,
                request.SizeBytes,
                request.Sha256,
                request.IssuedOn,
                request.ExpiresOn,
                request.Notes),
            ct);

        if (validation.IsFailure)
        {
            return Result<DocumentDto>.Failure(validation.Error);
        }

        var values = validation.Value;

        try
        {
            await connection.ExecuteAsync(new CommandDefinition(
                UpdateSql,
                new
                {
                    Id = command.DocumentId,
                    values.PartyId,
                    values.AssetId,
                    values.ExpenseId,
                    values.ContractId,
                    values.DocumentTypeId,
                    values.Title,
                    values.StoragePath,
                    values.ContentType,
                    values.SizeBytes,
                    values.Sha256,
                    values.IssuedOn,
                    values.ExpiresOn,
                    values.Notes
                },
                transaction,
                cancellationToken: ct));
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return Result<DocumentDto>.Failure(new Error(
                "PARENT_NOT_FOUND",
                "الجهة المرتبطة بالمستند (أصل / مصروف / عقد) غير موجودة.",
                ErrorType.Validation));
        }

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "Document",
            command.DocumentId.ToString(CultureInfo.InvariantCulture),
            $"تعديل مستند: {values.Title}",
            ct);

        var updated = await PlatformData.LoadDocumentAsync(connection, transaction, command.DocumentId, ct)
            ?? throw new InvalidOperationException("The updated document could not be reloaded.");

        return Result<DocumentDto>.Success(updated);
    }
}
