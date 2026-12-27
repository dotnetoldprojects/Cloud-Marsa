using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application.DriverTypes;

public sealed record GetDriverTypesQuery : IQuery<IReadOnlyList<DriverTypeDto>>;

public sealed record CreateDriverTypeCommand(int ActorUserId, CreateDriverTypeRequest Request) : ICommand<DriverTypeDto>;

public sealed record UpdateDriverTypeCommand(int ActorUserId, int DriverTypeId, UpdateDriverTypeRequest Request) : ICommand<DriverTypeDto>;

internal static class DriverTypeValidation
{
    private static readonly Regex CodeRegex = new(@"^[A-Z0-9_]{2,20}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static Result<(string Code, string NameAr)> Validate(string? code, string? nameAr)
    {
        var normalizedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (!CodeRegex.IsMatch(normalizedCode))
        {
            return Result<(string, string)>.Failure(FleetData.Validation(
                "كود نوع السائق لازم يكون من 2 إلى 20 حرفًا (A-Z أو أرقام أو _)."));
        }

        var normalizedNameAr = nameAr?.Trim() ?? string.Empty;
        if (normalizedNameAr.Length is 0 or > 50)
        {
            return Result<(string, string)>.Failure(FleetData.Validation("اسم نوع السائق مطلوب (حتى 50 حرفًا)."));
        }

        return Result<(string, string)>.Success((normalizedCode, normalizedNameAr));
    }
}

internal sealed class GetDriverTypesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetDriverTypesQuery, IReadOnlyList<DriverTypeDto>>
{
    public async Task<Result<IReadOnlyList<DriverTypeDto>>> Handle(GetDriverTypesQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var items = (await connection.QueryAsync<DriverTypeDto>(new CommandDefinition(
            "SELECT Id, RTRIM(Code) AS Code, NameAr FROM ops.DriverTypes ORDER BY Id",
            cancellationToken: ct))).AsList();

        return Result<IReadOnlyList<DriverTypeDto>>.Success(items);
    }
}

internal sealed class CreateDriverTypeHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<CreateDriverTypeCommand, DriverTypeDto>
{
    public async Task<Result<DriverTypeDto>> Handle(CreateDriverTypeCommand command, CancellationToken ct)
    {
        var validation = DriverTypeValidation.Validate(command.Request.Code, command.Request.NameAr);
        if (validation.IsFailure)
        {
            return Result<DriverTypeDto>.Failure(validation.Error);
        }

        var (code, nameAr) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.DriverTypes WHERE Code = @Code",
            new { Code = code },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<DriverTypeDto>.Failure(FleetData.Conflict(
                "DRIVER_TYPE_CODE_TAKEN", $"كود نوع السائق '{code}' مستخدم بالفعل."));
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "INSERT INTO ops.DriverTypes (Code, NameAr) OUTPUT INSERTED.Id VALUES (@Code, @NameAr)",
            new { Code = code, NameAr = nameAr },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "DriverType",
            id.ToString(CultureInfo.InvariantCulture),
            $"إنشاء نوع سائق: {code} - {nameAr}",
            ct);

        return Result<DriverTypeDto>.Success(new DriverTypeDto(id, code, nameAr));
    }
}

internal sealed class UpdateDriverTypeHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<UpdateDriverTypeCommand, DriverTypeDto>
{
    public async Task<Result<DriverTypeDto>> Handle(UpdateDriverTypeCommand command, CancellationToken ct)
    {
        var validation = DriverTypeValidation.Validate(command.Request.Code, command.Request.NameAr);
        if (validation.IsFailure)
        {
            return Result<DriverTypeDto>.Failure(validation.Error);
        }

        var (code, nameAr) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.DriverTypes WHERE Id = @Id",
            new { Id = command.DriverTypeId },
            transaction,
            cancellationToken: ct));
        if (exists == 0)
        {
            return Result<DriverTypeDto>.Failure(FleetData.NotFound("DRIVER_TYPE_NOT_FOUND", "نوع السائق غير موجود."));
        }

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.DriverTypes WHERE Code = @Code AND Id <> @Id",
            new { Code = code, Id = command.DriverTypeId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<DriverTypeDto>.Failure(FleetData.Conflict(
                "DRIVER_TYPE_CODE_TAKEN", $"كود نوع السائق '{code}' مستخدم بالفعل."));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.DriverTypes SET Code = @Code, NameAr = @NameAr WHERE Id = @Id",
            new { Id = command.DriverTypeId, Code = code, NameAr = nameAr },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "DriverType",
            command.DriverTypeId.ToString(CultureInfo.InvariantCulture),
            $"تعديل نوع سائق: {code} - {nameAr}",
            ct);

        return Result<DriverTypeDto>.Success(new DriverTypeDto(command.DriverTypeId, code, nameAr));
    }
}
