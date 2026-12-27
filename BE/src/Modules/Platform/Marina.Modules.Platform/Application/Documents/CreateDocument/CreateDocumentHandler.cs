using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;
using Microsoft.Data.SqlClient;

namespace Marina.Modules.Platform.Application.Documents.CreateDocument;

public sealed record CreateDocumentCommand(int ActorUserId, CreateDocumentRequest Request) : ICommand<DocumentDto>;

internal sealed class CreateDocumentHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IClock clock)
    : ICommandHandler<CreateDocumentCommand, DocumentDto>
{
    private const string InsertSql = """
        INSERT INTO core.Documents
            (PartyId, AssetId, ExpenseId, ContractId, DocumentTypeId, Title, StoragePath, ContentType,
             SizeBytes, Sha256, IssuedOn, ExpiresOn, Notes, UploadedAt, UploadedBy)
        OUTPUT INSERTED.Id
        VALUES
            (@PartyId, @AssetId, @ExpenseId, @ContractId, @DocumentTypeId, @Title, @StoragePath, @ContentType,
             @SizeBytes, CONVERT(binary(32), @Sha256, 2), @IssuedOn, @ExpiresOn, @Notes, @UploadedAt, @UploadedBy)
        """;

    public async Task<Result<DocumentDto>> Handle(CreateDocumentCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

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
        int id;

        try
        {
            id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                InsertSql,
                new
                {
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
                    values.Notes,
                    UploadedAt = clock.UtcNow,
                    UploadedBy = command.ActorUserId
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
            AuditActions.Create,
            "Document",
            id.ToString(CultureInfo.InvariantCulture),
            $"إنشاء مستند: {values.Title}",
            ct);

        var created = await PlatformData.LoadDocumentAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created document could not be reloaded.");

        return Result<DocumentDto>.Success(created);
    }
}
