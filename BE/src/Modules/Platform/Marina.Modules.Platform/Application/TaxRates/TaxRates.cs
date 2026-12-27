using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.TaxRates;

public sealed record GetTaxRatesQuery : IQuery<IReadOnlyList<TaxRateDto>>;

public sealed record CreateTaxRateCommand(int ActorUserId, CreateTaxRateRequest Request) : ICommand<TaxRateDto>;

public sealed record UpdateTaxRateCommand(int ActorUserId, int TaxRateId, UpdateTaxRateRequest Request) : ICommand<TaxRateDto>;

internal static class TaxRateValidation
{
    private static readonly Regex CodeRegex = new(@"^[A-Z0-9]{1,10}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static Result<(string Code, string NameAr, decimal RatePercent)> Validate(string? code, string? nameAr, decimal ratePercent)
    {
        var normalizedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (!CodeRegex.IsMatch(normalizedCode))
        {
            return Result<(string, string, decimal)>.Failure(new Error(
                "VALIDATION_ERROR",
                "كود الضريبة لازم يكون من 1 إلى 10 حروف (A-Z أو أرقام).",
                ErrorType.Validation));
        }

        var normalizedNameAr = nameAr?.Trim() ?? string.Empty;
        if (normalizedNameAr.Length is 0 or > 50)
        {
            return Result<(string, string, decimal)>.Failure(new Error(
                "VALIDATION_ERROR",
                "اسم الضريبة بالعربي مطلوب (حتى 50 حرفًا).",
                ErrorType.Validation));
        }

        var rate = decimal.Round(ratePercent, 2, MidpointRounding.AwayFromZero);
        if (rate is < 0 or > 100)
        {
            return Result<(string, string, decimal)>.Failure(new Error(
                "VALIDATION_ERROR",
                "نسبة الضريبة لازم تكون بين 0 و100.",
                ErrorType.Validation));
        }

        return Result<(string, string, decimal)>.Success((normalizedCode, normalizedNameAr, rate));
    }
}

internal sealed class GetTaxRatesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetTaxRatesQuery, IReadOnlyList<TaxRateDto>>
{
    public async Task<Result<IReadOnlyList<TaxRateDto>>> Handle(GetTaxRatesQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var items = (await connection.QueryAsync<TaxRateDto>(new CommandDefinition(
            "SELECT Id, RTRIM(Code) AS Code, NameAr, RatePercent, IsActive FROM core.TaxRates ORDER BY Id",
            cancellationToken: ct))).AsList();

        return Result<IReadOnlyList<TaxRateDto>>.Success(items);
    }
}

internal sealed class CreateTaxRateHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<CreateTaxRateCommand, TaxRateDto>
{
    public async Task<Result<TaxRateDto>> Handle(CreateTaxRateCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = TaxRateValidation.Validate(request.Code, request.NameAr, request.RatePercent);
        if (validation.IsFailure)
        {
            return Result<TaxRateDto>.Failure(validation.Error);
        }

        var (code, nameAr, rate) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM core.TaxRates WHERE Code = @Code",
            new { Code = code },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<TaxRateDto>.Failure(new Error(
                "TAX_RATE_CODE_TAKEN", $"كود الضريبة '{code}' مستخدم بالفعل.", ErrorType.Conflict));
        }

        var isActive = request.IsActive ?? true;
        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO core.TaxRates (Code, NameAr, RatePercent, IsActive)
            OUTPUT INSERTED.Id
            VALUES (@Code, @NameAr, @RatePercent, @IsActive)
            """,
            new { Code = code, NameAr = nameAr, RatePercent = rate, IsActive = isActive },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "TaxRate",
            id.ToString(CultureInfo.InvariantCulture),
            $"إنشاء ضريبة: {code} - {nameAr} ({rate}%)",
            ct);

        return Result<TaxRateDto>.Success(new TaxRateDto(id, code, nameAr, rate, isActive));
    }
}

internal sealed class UpdateTaxRateHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<UpdateTaxRateCommand, TaxRateDto>
{
    public async Task<Result<TaxRateDto>> Handle(UpdateTaxRateCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = TaxRateValidation.Validate(request.Code, request.NameAr, request.RatePercent);
        if (validation.IsFailure)
        {
            return Result<TaxRateDto>.Failure(validation.Error);
        }

        var (code, nameAr, rate) = validation.Value;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM core.TaxRates WHERE Id = @Id",
            new { Id = command.TaxRateId },
            transaction,
            cancellationToken: ct));
        if (exists == 0)
        {
            return Result<TaxRateDto>.Failure(new Error("TAX_RATE_NOT_FOUND", "الضريبة غير موجودة.", ErrorType.NotFound));
        }

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM core.TaxRates WHERE Code = @Code AND Id <> @Id",
            new { Code = code, Id = command.TaxRateId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<TaxRateDto>.Failure(new Error(
                "TAX_RATE_CODE_TAKEN", $"كود الضريبة '{code}' مستخدم بالفعل.", ErrorType.Conflict));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE core.TaxRates
            SET Code = @Code, NameAr = @NameAr, RatePercent = @RatePercent, IsActive = @IsActive
            WHERE Id = @Id
            """,
            new { Id = command.TaxRateId, Code = code, NameAr = nameAr, RatePercent = rate, IsActive = request.IsActive },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "TaxRate",
            command.TaxRateId.ToString(CultureInfo.InvariantCulture),
            $"تعديل ضريبة: {code} - {nameAr} ({rate}%)",
            ct);

        return Result<TaxRateDto>.Success(new TaxRateDto(command.TaxRateId, code, nameAr, rate, request.IsActive));
    }
}
