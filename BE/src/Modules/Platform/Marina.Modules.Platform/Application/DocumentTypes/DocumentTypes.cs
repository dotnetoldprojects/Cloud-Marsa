using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.DocumentTypes;

public sealed record GetDocumentTypesQuery : IQuery<IReadOnlyList<DocumentTypeDto>>;

public sealed record CreateDocumentTypeCommand(int ActorUserId, CreateDocumentTypeRequest Request) : ICommand<DocumentTypeDto>;

public sealed record UpdateDocumentTypeCommand(int ActorUserId, int DocumentTypeId, UpdateDocumentTypeRequest Request) : ICommand<DocumentTypeDto>;

internal sealed class GetDocumentTypesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetDocumentTypesQuery, IReadOnlyList<DocumentTypeDto>>
{
    public async Task<Result<IReadOnlyList<DocumentTypeDto>>> Handle(GetDocumentTypesQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var items = (await connection.QueryAsync<DocumentTypeDto>(new CommandDefinition(
            "SELECT Id, NameAr, RequiresExpiry FROM core.DocumentTypes ORDER BY Id",
            cancellationToken: ct))).AsList();

        return Result<IReadOnlyList<DocumentTypeDto>>.Success(items);
    }
}

internal sealed class CreateDocumentTypeHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<CreateDocumentTypeCommand, DocumentTypeDto>
{
    public async Task<Result<DocumentTypeDto>> Handle(CreateDocumentTypeCommand command, CancellationToken ct)
    {
        var nameAr = command.Request.NameAr?.Trim() ?? string.Empty;
        if (nameAr.Length is 0 or > 80)
        {
            return Result<DocumentTypeDto>.Failure(new Error(
                "VALIDATION_ERROR", "اسم نوع المستند مطلوب (حتى 80 حرفًا).", ErrorType.Validation));
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM core.DocumentTypes WHERE NameAr = @NameAr",
            new { NameAr = nameAr },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<DocumentTypeDto>.Failure(new Error(
                "DOCUMENT_TYPE_NAME_TAKEN", "يوجد نوع مستند بنفس الاسم بالفعل.", ErrorType.Conflict));
        }

        var requiresExpiry = command.Request.RequiresExpiry ?? false;
        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO core.DocumentTypes (NameAr, RequiresExpiry)
            OUTPUT INSERTED.Id
            VALUES (@NameAr, @RequiresExpiry)
            """,
            new { NameAr = nameAr, RequiresExpiry = requiresExpiry },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "DocumentType",
            id.ToString(CultureInfo.InvariantCulture),
            $"إنشاء نوع مستند: {nameAr}",
            ct);

        return Result<DocumentTypeDto>.Success(new DocumentTypeDto(id, nameAr, requiresExpiry));
    }
}

internal sealed class UpdateDocumentTypeHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<UpdateDocumentTypeCommand, DocumentTypeDto>
{
    public async Task<Result<DocumentTypeDto>> Handle(UpdateDocumentTypeCommand command, CancellationToken ct)
    {
        var nameAr = command.Request.NameAr?.Trim() ?? string.Empty;
        if (nameAr.Length is 0 or > 80)
        {
            return Result<DocumentTypeDto>.Failure(new Error(
                "VALIDATION_ERROR", "اسم نوع المستند مطلوب (حتى 80 حرفًا).", ErrorType.Validation));
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM core.DocumentTypes WHERE Id = @Id",
            new { Id = command.DocumentTypeId },
            transaction,
            cancellationToken: ct));
        if (exists == 0)
        {
            return Result<DocumentTypeDto>.Failure(new Error(
                "DOCUMENT_TYPE_NOT_FOUND", "نوع المستند غير موجود.", ErrorType.NotFound));
        }

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM core.DocumentTypes WHERE NameAr = @NameAr AND Id <> @Id",
            new { NameAr = nameAr, Id = command.DocumentTypeId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<DocumentTypeDto>.Failure(new Error(
                "DOCUMENT_TYPE_NAME_TAKEN", "يوجد نوع مستند بنفس الاسم بالفعل.", ErrorType.Conflict));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE core.DocumentTypes SET NameAr = @NameAr, RequiresExpiry = @RequiresExpiry WHERE Id = @Id",
            new { Id = command.DocumentTypeId, NameAr = nameAr, RequiresExpiry = command.Request.RequiresExpiry },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "DocumentType",
            command.DocumentTypeId.ToString(CultureInfo.InvariantCulture),
            $"تعديل نوع مستند: {nameAr}",
            ct);

        return Result<DocumentTypeDto>.Success(new DocumentTypeDto(command.DocumentTypeId, nameAr, command.Request.RequiresExpiry));
    }
}
