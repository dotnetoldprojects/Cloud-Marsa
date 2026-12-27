using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.Departments;

public sealed record CreateDepartmentCommand(int ActorUserId, CreateDepartmentRequest Request) : ICommand<DepartmentDto>;

public sealed record UpdateDepartmentCommand(int ActorUserId, int DepartmentId, UpdateDepartmentRequest Request) : ICommand<DepartmentDto>;

internal static class DepartmentValidation
{
    private static readonly Regex CodeRegex = new(@"^[A-Z0-9_]{2,20}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static Result<(string Code, string NameAr, string? NameEn)> Validate(string? code, string? nameAr, string? nameEn)
    {
        var normalizedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (!CodeRegex.IsMatch(normalizedCode))
        {
            return Result<(string, string, string?)>.Failure(new Error(
                "VALIDATION_ERROR",
                "كود القسم لازم يكون من 2 إلى 20 حرفًا (A-Z أو أرقام أو _).",
                ErrorType.Validation));
        }

        var normalizedNameAr = nameAr?.Trim() ?? string.Empty;
        if (normalizedNameAr.Length is 0 or > 80)
        {
            return Result<(string, string, string?)>.Failure(new Error(
                "VALIDATION_ERROR",
                "اسم القسم بالعربي مطلوب (حتى 80 حرفًا).",
                ErrorType.Validation));
        }

        var normalizedNameEn = PlatformData.NormalizeOptional(nameEn);
        if (normalizedNameEn is { Length: > 80 })
        {
            return Result<(string, string, string?)>.Failure(new Error(
                "VALIDATION_ERROR",
                "اسم القسم بالإنجليزي طويل جدًا (80 حرفًا كحد أقصى).",
                ErrorType.Validation));
        }

        return Result<(string, string, string?)>.Success((normalizedCode, normalizedNameAr, normalizedNameEn));
    }
}

internal sealed class CreateDepartmentHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<CreateDepartmentCommand, DepartmentDto>
{
    public async Task<Result<DepartmentDto>> Handle(CreateDepartmentCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = DepartmentValidation.Validate(request.Code, request.NameAr, request.NameEn);
        if (validation.IsFailure)
        {
            return Result<DepartmentDto>.Failure(validation.Error);
        }

        var (code, nameAr, nameEn) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM core.Departments WHERE Code = @Code",
            new { Code = code },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<DepartmentDto>.Failure(new Error(
                "DEPARTMENT_CODE_TAKEN",
                $"كود القسم '{code}' مستخدم بالفعل.",
                ErrorType.Conflict));
        }

        var isActive = request.IsActive ?? true;
        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO core.Departments (Code, NameAr, NameEn, IsActive)
            OUTPUT INSERTED.Id
            VALUES (@Code, @NameAr, @NameEn, @IsActive)
            """,
            new { Code = code, NameAr = nameAr, NameEn = nameEn, IsActive = isActive },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "Department",
            id.ToString(CultureInfo.InvariantCulture),
            $"إنشاء قسم: {code} - {nameAr}",
            ct);

        return Result<DepartmentDto>.Success(new DepartmentDto(id, code, nameAr, nameEn, isActive));
    }
}

internal sealed class UpdateDepartmentHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<UpdateDepartmentCommand, DepartmentDto>
{
    public async Task<Result<DepartmentDto>> Handle(UpdateDepartmentCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = DepartmentValidation.Validate(request.Code, request.NameAr, request.NameEn);
        if (validation.IsFailure)
        {
            return Result<DepartmentDto>.Failure(validation.Error);
        }

        var (code, nameAr, nameEn) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var current = await connection.QuerySingleOrDefaultAsync<DepartmentDto>(new CommandDefinition(
            "SELECT Id, Code, NameAr, NameEn, IsActive FROM core.Departments WHERE Id = @Id",
            new { Id = command.DepartmentId },
            transaction,
            cancellationToken: ct));
        if (current is null)
        {
            return Result<DepartmentDto>.Failure(new Error("DEPARTMENT_NOT_FOUND", "القسم غير موجود.", ErrorType.NotFound));
        }

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM core.Departments WHERE Code = @Code AND Id <> @Id",
            new { Code = code, Id = command.DepartmentId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<DepartmentDto>.Failure(new Error(
                "DEPARTMENT_CODE_TAKEN",
                $"كود القسم '{code}' مستخدم بالفعل.",
                ErrorType.Conflict));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE core.Departments
            SET Code = @Code, NameAr = @NameAr, NameEn = @NameEn, IsActive = @IsActive
            WHERE Id = @Id
            """,
            new { Id = command.DepartmentId, Code = code, NameAr = nameAr, NameEn = nameEn, IsActive = request.IsActive },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "Department",
            command.DepartmentId.ToString(CultureInfo.InvariantCulture),
            $"تعديل قسم: {code} - {nameAr}",
            ct);

        return Result<DepartmentDto>.Success(new DepartmentDto(command.DepartmentId, code, nameAr, nameEn, request.IsActive));
    }
}
