using System.Data.Common;
using System.Text.RegularExpressions;
using Dapper;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application;

internal sealed record PartyInput(
    byte PartyKind,
    string? FullNameAr,
    string? FullNameEn,
    byte? NationalIdType,
    string? NationalId,
    DateTime? NationalIdExpiry,
    DateTime? BirthDate,
    string? Mobile,
    string? Email,
    string? Address,
    string? TaxNumber,
    bool IsActive);

internal sealed record PartyValues(
    byte PartyKind,
    string FullNameAr,
    string? FullNameEn,
    byte? NationalIdType,
    string? NationalId,
    DateTime? NationalIdExpiry,
    DateTime? BirthDate,
    string? Mobile,
    string? Email,
    string? Address,
    string? TaxNumber,
    bool IsActive);

internal sealed record DocumentInput(
    int? PartyId,
    int? AssetId,
    int? ExpenseId,
    int? ContractId,
    int DocumentTypeId,
    string? Title,
    string? StoragePath,
    string? ContentType,
    long? SizeBytes,
    string? Sha256,
    DateTime? IssuedOn,
    DateTime? ExpiresOn,
    string? Notes);

internal sealed record DocumentValues(
    int? PartyId,
    int? AssetId,
    int? ExpenseId,
    int? ContractId,
    int DocumentTypeId,
    string Title,
    string StoragePath,
    string? ContentType,
    long? SizeBytes,
    string? Sha256,
    DateTime? IssuedOn,
    DateTime? ExpiresOn,
    string? Notes);

internal static class PlatformData
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex Sha256Regex = new(
        @"^[0-9A-Fa-f]{64}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private const string PartySelectSql = """
        SELECT Id, PartyKind, FullNameAr, FullNameEn, NationalIdType, NationalId, NationalIdExpiry,
               BirthDate, Mobile, Email, Address, TaxNumber, IsActive, CreatedAt
        FROM core.Parties
        """;

    internal const string DocumentSelectSql = """
        SELECT d.Id, d.PartyId, d.AssetId, d.ExpenseId, d.ContractId, d.DocumentTypeId,
               dt.NameAr AS DocumentTypeNameAr, p.FullNameAr AS PartyFullNameAr,
               d.Title, d.StoragePath, d.ContentType, d.SizeBytes,
               CONVERT(varchar(64), d.Sha256, 2) AS Sha256,
               d.IssuedOn, d.ExpiresOn, d.Notes, d.UploadedAt, d.UploadedBy
        FROM core.Documents d
        INNER JOIN core.DocumentTypes dt ON dt.Id = d.DocumentTypeId
        LEFT JOIN core.Parties p ON p.Id = d.PartyId
        """;

    public static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static async Task<PartyDto?> LoadPartyAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<PartyDto>(new CommandDefinition(
            PartySelectSql + " WHERE Id = @Id",
            new { Id = id },
            transaction,
            cancellationToken: ct));

    public static async Task<DocumentDto?> LoadDocumentAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<DocumentDto>(new CommandDefinition(
            DocumentSelectSql + " WHERE d.Id = @Id",
            new { Id = id },
            transaction,
            cancellationToken: ct));

    public static string EscapeLike(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal)
        .Replace("_", "\\_", StringComparison.Ordinal)
        .Replace("[", "\\[", StringComparison.Ordinal);

    private static bool IsPlausibleDate(DateTime? value) =>
        value is null || (value.Value.Year >= 1900 && value.Value.Year <= 2200);

    public static async Task<Result<PartyValues>> ValidatePartyAsync(
        DbConnection connection,
        DbTransaction transaction,
        PartyInput input,
        int? excludeId,
        DateTime utcNow,
        CancellationToken ct)
    {
        if (input.PartyKind is not (1 or 2))
        {
            return FailParty("VALIDATION_ERROR", "نوع الشخص لازم يكون 1 (فرد) أو 2 (شركة).");
        }

        var fullNameAr = input.FullNameAr?.Trim() ?? string.Empty;
        if (fullNameAr.Length is 0 or > 150)
        {
            return FailParty("VALIDATION_ERROR", "الاسم الكامل بالعربي مطلوب (حتى 150 حرفًا).");
        }

        var fullNameEn = NormalizeOptional(input.FullNameEn);
        if (fullNameEn is { Length: > 150 })
        {
            return FailParty("VALIDATION_ERROR", "الاسم بالإنجليزي طويل جدًا (150 حرفًا كحد أقصى).");
        }

        var nationalIdType = input.NationalIdType;
        var nationalId = NormalizeOptional(input.NationalId);

        if (nationalIdType is not null && nationalIdType is not (1 or 2 or 3))
        {
            return FailParty("VALIDATION_ERROR", "نوع الهوية لازم يكون 1 (هوية وطنية) أو 2 (إقامة) أو 3 (جواز سفر).");
        }

        if (nationalIdType is not null && nationalId is null)
        {
            return FailParty("VALIDATION_ERROR", "رقم الهوية مطلوب مع نوع الهوية.");
        }

        if (nationalIdType is null && nationalId is not null)
        {
            return FailParty("VALIDATION_ERROR", "نوع الهوية مطلوب مع رقم الهوية.");
        }

        if (nationalId is { Length: > 30 })
        {
            return FailParty("VALIDATION_ERROR", "رقم الهوية طويل جدًا (30 حرفًا كحد أقصى).");
        }

        var nationalIdExpiry = input.NationalIdExpiry?.Date;
        if (!IsPlausibleDate(nationalIdExpiry))
        {
            return FailParty("VALIDATION_ERROR", "تاريخ انتهاء الهوية غير صحيح.");
        }

        var birthDate = input.BirthDate?.Date;
        if (birthDate is not null && (!IsPlausibleDate(birthDate) || birthDate > utcNow.Date))
        {
            return FailParty("VALIDATION_ERROR", "تاريخ الميلاد غير صحيح (لازم يكون تاريخًا في الماضي).");
        }

        var mobile = NormalizeOptional(input.Mobile);
        if (mobile is { Length: > 20 })
        {
            return FailParty("VALIDATION_ERROR", "رقم الموبايل طويل جدًا (20 رقمًا كحد أقصى).");
        }

        var email = NormalizeOptional(input.Email);
        if (email is not null && (email.Length > 150 || !EmailRegex.IsMatch(email)))
        {
            return FailParty("VALIDATION_ERROR", "البريد الإلكتروني غير صحيح.");
        }

        var address = NormalizeOptional(input.Address);
        if (address is { Length: > 300 })
        {
            return FailParty("VALIDATION_ERROR", "العنوان طويل جدًا (300 حرف كحد أقصى).");
        }

        var taxNumber = NormalizeOptional(input.TaxNumber);
        if (taxNumber is { Length: > 30 })
        {
            return FailParty("VALIDATION_ERROR", "الرقم الضريبي طويل جدًا (30 حرفًا كحد أقصى).");
        }

        if (nationalId is not null)
        {
            var sql = excludeId is null
                ? """
                  SELECT COUNT(1) FROM core.Parties
                  WHERE NationalIdType = @NationalIdType AND NationalId = @NationalId
                  """
                : """
                  SELECT COUNT(1) FROM core.Parties
                  WHERE NationalIdType = @NationalIdType AND NationalId = @NationalId AND Id <> @ExcludeId
                  """;

            var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                sql,
                new
                {
                    NationalIdType = nationalIdType,
                    NationalId = nationalId,
                    ExcludeId = excludeId ?? 0
                },
                transaction,
                cancellationToken: ct));

            if (taken > 0)
            {
                return Result<PartyValues>.Failure(new Error(
                    "NATIONAL_ID_TAKEN",
                    "رقم الهوية مسجل بالفعل لشخص آخر.",
                    ErrorType.Conflict));
            }
        }

        return Result<PartyValues>.Success(new PartyValues(
            input.PartyKind,
            fullNameAr,
            fullNameEn,
            nationalIdType,
            nationalId,
            nationalIdExpiry,
            birthDate,
            mobile,
            email,
            address,
            taxNumber,
            input.IsActive));
    }

    public static async Task<Result<DocumentValues>> ValidateDocumentAsync(
        DbConnection connection,
        DbTransaction transaction,
        DocumentInput input,
        CancellationToken ct)
    {
        var parentIds = new[] { input.PartyId, input.AssetId, input.ExpenseId, input.ContractId };
        if (parentIds.Any(id => id is <= 0) || parentIds.Count(id => id is not null) != 1)
        {
            return FailDocument("DOCUMENT_PARENT_INVALID", "المستند لازم يكون مرتبط بجهة واحدة فقط: شخص أو أصل أو مصروف أو عقد.");
        }

        var requiresExpiry = await connection.ExecuteScalarAsync<bool?>(new CommandDefinition(
            "SELECT RequiresExpiry FROM core.DocumentTypes WHERE Id = @Id",
            new { Id = input.DocumentTypeId },
            transaction,
            cancellationToken: ct));
        if (requiresExpiry is null)
        {
            return FailDocument("DOCUMENT_TYPE_NOT_FOUND", "نوع المستند غير موجود.");
        }

        if (input.PartyId is { } partyId)
        {
            var partyExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM core.Parties WHERE Id = @Id",
                new { Id = partyId },
                transaction,
                cancellationToken: ct));
            if (partyExists == 0)
            {
                return Result<DocumentValues>.Failure(new Error(
                    "PARTY_NOT_FOUND",
                    "الشخص المرتبط بالمستند غير موجود.",
                    ErrorType.NotFound));
            }
        }

        var title = input.Title?.Trim() ?? string.Empty;
        if (title.Length is 0 or > 200)
        {
            return FailDocument("VALIDATION_ERROR", "عنوان المستند مطلوب (حتى 200 حرف).");
        }

        var storagePath = input.StoragePath?.Trim() ?? string.Empty;
        if (storagePath.Length is 0 or > 400)
        {
            return FailDocument("VALIDATION_ERROR", "مسار تخزين المستند مطلوب (حتى 400 حرف).");
        }

        var contentType = NormalizeOptional(input.ContentType);
        if (contentType is { Length: > 100 })
        {
            return FailDocument("VALIDATION_ERROR", "نوع المحتوى طويل جدًا (100 حرف كحد أقصى).");
        }

        if (input.SizeBytes is < 0)
        {
            return FailDocument("VALIDATION_ERROR", "حجم الملف لا يمكن أن يكون سالبًا.");
        }

        var sha256 = NormalizeOptional(input.Sha256);
        if (sha256 is not null && !Sha256Regex.IsMatch(sha256))
        {
            return FailDocument("INVALID_SHA256", "بصمة الملف (SHA-256) لازم تكون 64 حرفًا hexadecimal.");
        }

        var issuedOn = input.IssuedOn?.Date;
        var expiresOn = input.ExpiresOn?.Date;
        if (!IsPlausibleDate(issuedOn) || !IsPlausibleDate(expiresOn))
        {
            return FailDocument("VALIDATION_ERROR", "تاريخ الإصدار أو الانتهاء غير صحيح.");
        }

        if (issuedOn is not null && expiresOn is not null && expiresOn < issuedOn)
        {
            return FailDocument("EXPIRY_BEFORE_ISSUE", "تاريخ انتهاء المستند لا يمكن أن يكون قبل تاريخ الإصدار.");
        }

        if (requiresExpiry.Value && expiresOn is null)
        {
            return FailDocument("EXPIRY_DATE_REQUIRED", "نوع المستند ده يتطلب تاريخ انتهاء.");
        }

        var notes = NormalizeOptional(input.Notes);
        if (notes is { Length: > 500 })
        {
            return FailDocument("VALIDATION_ERROR", "ملاحظات المستند طويلة جدًا (500 حرف كحد أقصى).");
        }

        return Result<DocumentValues>.Success(new DocumentValues(
            input.PartyId,
            input.AssetId,
            input.ExpenseId,
            input.ContractId,
            input.DocumentTypeId,
            title,
            storagePath,
            contentType,
            input.SizeBytes,
            sha256?.ToUpperInvariant(),
            issuedOn,
            expiresOn,
            notes));
    }

    private static Result<PartyValues> FailParty(string code, string message) =>
        Result<PartyValues>.Failure(new Error(code, message, ErrorType.Validation));

    private static Result<DocumentValues> FailDocument(string code, string message) =>
        Result<DocumentValues>.Failure(new Error(code, message, ErrorType.Validation));
}
