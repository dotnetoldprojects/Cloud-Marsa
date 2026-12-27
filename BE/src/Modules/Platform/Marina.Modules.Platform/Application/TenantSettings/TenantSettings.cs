using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.TenantSettings;

public sealed record GetTenantSettingsQuery : IQuery<TenantSettingsDto>;

public sealed record UpdateTenantSettingsCommand(int ActorUserId, UpdateTenantSettingsRequest Request) : ICommand<TenantSettingsDto>;

internal sealed class GetTenantSettingsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetTenantSettingsQuery, TenantSettingsDto>
{
    private const string Sql = """
        SELECT Id, CompanyNameAr, CompanyNameEn, TaxRegistrationNo, CommercialRegistrationNo,
               NationalAddress, Phone, Email, RTRIM(CurrencyCode) AS CurrencyCode, TimeZoneId,
               PricesIncludeTax, UpdatedAt
        FROM core.TenantSettings
        WHERE Id = 1
        """;

    public async Task<Result<TenantSettingsDto>> Handle(GetTenantSettingsQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var settings = await connection.QuerySingleOrDefaultAsync<TenantSettingsDto>(
            new CommandDefinition(Sql, cancellationToken: ct));

        return settings is null
            ? Result<TenantSettingsDto>.Failure(new Error(
                "TENANT_SETTINGS_NOT_FOUND", "إعدادات الشركة غير موجودة.", ErrorType.NotFound))
            : Result<TenantSettingsDto>.Success(settings);
    }
}

internal sealed class UpdateTenantSettingsHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IClock clock)
    : ICommandHandler<UpdateTenantSettingsCommand, TenantSettingsDto>
{
    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex CurrencyRegex = new(
        @"^[A-Z]{3}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private const string SelectSql = """
        SELECT Id, CompanyNameAr, CompanyNameEn, TaxRegistrationNo, CommercialRegistrationNo,
               NationalAddress, Phone, Email, RTRIM(CurrencyCode) AS CurrencyCode, TimeZoneId,
               PricesIncludeTax, UpdatedAt
        FROM core.TenantSettings
        WHERE Id = 1
        """;

    public async Task<Result<TenantSettingsDto>> Handle(UpdateTenantSettingsCommand command, CancellationToken ct)
    {
        var request = command.Request;

        var companyNameAr = request.CompanyNameAr?.Trim() ?? string.Empty;
        if (companyNameAr.Length is 0 or > 200)
        {
            return Fail("VALIDATION_ERROR", "اسم الشركة بالعربي مطلوب (حتى 200 حرف).");
        }

        var companyNameEn = PlatformData.NormalizeOptional(request.CompanyNameEn);
        if (companyNameEn is { Length: > 200 })
        {
            return Fail("VALIDATION_ERROR", "اسم الشركة بالإنجليزي طويل جدًا (200 حرف كحد أقصى).");
        }

        var taxRegistrationNo = PlatformData.NormalizeOptional(request.TaxRegistrationNo);
        if (taxRegistrationNo is { Length: > 30 })
        {
            return Fail("VALIDATION_ERROR", "الرقم الضريبي طويل جدًا (30 حرفًا كحد أقصى).");
        }

        var commercialRegistrationNo = PlatformData.NormalizeOptional(request.CommercialRegistrationNo);
        if (commercialRegistrationNo is { Length: > 30 })
        {
            return Fail("VALIDATION_ERROR", "رقم السجل التجاري طويل جدًا (30 حرفًا كحد أقصى).");
        }

        var nationalAddress = PlatformData.NormalizeOptional(request.NationalAddress);
        if (nationalAddress is { Length: > 300 })
        {
            return Fail("VALIDATION_ERROR", "العنوان الوطني طويل جدًا (300 حرف كحد أقصى).");
        }

        var phone = PlatformData.NormalizeOptional(request.Phone);
        if (phone is { Length: > 30 })
        {
            return Fail("VALIDATION_ERROR", "رقم الهاتف طويل جدًا (30 حرفًا كحد أقصى).");
        }

        var email = PlatformData.NormalizeOptional(request.Email);
        if (email is not null && (email.Length > 150 || !EmailRegex.IsMatch(email)))
        {
            return Fail("VALIDATION_ERROR", "البريد الإلكتروني غير صحيح.");
        }

        var currencyCode = (request.CurrencyCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!CurrencyRegex.IsMatch(currencyCode))
        {
            return Fail("VALIDATION_ERROR", "كود العملة لازم يكون 3 حروف إنجليزية (مثل SAR).");
        }

        var timeZoneId = request.TimeZoneId?.Trim() ?? string.Empty;
        if (timeZoneId.Length is 0 or > 100 || !IsKnownTimeZone(timeZoneId))
        {
            return Fail("VALIDATION_ERROR", "المنطقة الزمنية غير معروفة.");
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var affected = await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE core.TenantSettings
            SET CompanyNameAr = @CompanyNameAr,
                CompanyNameEn = @CompanyNameEn,
                TaxRegistrationNo = @TaxRegistrationNo,
                CommercialRegistrationNo = @CommercialRegistrationNo,
                NationalAddress = @NationalAddress,
                Phone = @Phone,
                Email = @Email,
                CurrencyCode = @CurrencyCode,
                TimeZoneId = @TimeZoneId,
                PricesIncludeTax = @PricesIncludeTax,
                UpdatedAt = @UpdatedAt
            WHERE Id = 1
            """,
            new
            {
                CompanyNameAr = companyNameAr,
                CompanyNameEn = companyNameEn,
                TaxRegistrationNo = taxRegistrationNo,
                CommercialRegistrationNo = commercialRegistrationNo,
                NationalAddress = nationalAddress,
                Phone = phone,
                Email = email,
                CurrencyCode = currencyCode,
                TimeZoneId = timeZoneId,
                request.PricesIncludeTax,
                UpdatedAt = clock.UtcNow
            },
            transaction,
            cancellationToken: ct));

        if (affected == 0)
        {
            return Result<TenantSettingsDto>.Failure(new Error(
                "TENANT_SETTINGS_NOT_FOUND", "إعدادات الشركة غير موجودة.", ErrorType.NotFound));
        }

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "TenantSettings",
            "1",
            $"تحديث إعدادات الشركة: {companyNameAr}",
            ct);

        var updated = await connection.QuerySingleAsync<TenantSettingsDto>(
            new CommandDefinition(SelectSql, transaction: transaction, cancellationToken: ct));

        return Result<TenantSettingsDto>.Success(updated);
    }

    private static bool IsKnownTimeZone(string timeZoneId)
    {
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }

    private static Result<TenantSettingsDto> Fail(string code, string message) =>
        Result<TenantSettingsDto>.Failure(new Error(code, message, ErrorType.Validation));
}
