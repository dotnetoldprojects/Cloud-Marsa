namespace Marina.Modules.Platform.Contracts;

public sealed record CreateDepartmentRequest(
    string Code,
    string NameAr,
    string? NameEn,
    bool? IsActive);

public sealed record UpdateDepartmentRequest(
    string Code,
    string NameAr,
    string? NameEn,
    bool IsActive);

public sealed record PartyDto(
    int Id,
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
    bool IsActive,
    DateTime CreatedAt);

public sealed record PartyPageDto(
    IReadOnlyList<PartyDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreatePartyRequest(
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
    bool? IsActive);

public sealed record UpdatePartyRequest(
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

public sealed record DocumentTypeDto(int Id, string NameAr, bool RequiresExpiry);

public sealed record CreateDocumentTypeRequest(string NameAr, bool? RequiresExpiry);

public sealed record UpdateDocumentTypeRequest(string NameAr, bool RequiresExpiry);

public sealed record TaxRateDto(
    int Id,
    string Code,
    string NameAr,
    decimal RatePercent,
    bool IsActive);

public sealed record CreateTaxRateRequest(
    string Code,
    string NameAr,
    decimal RatePercent,
    bool? IsActive);

public sealed record UpdateTaxRateRequest(
    string Code,
    string NameAr,
    decimal RatePercent,
    bool IsActive);

public sealed record DocumentDto(
    int Id,
    int? PartyId,
    int? AssetId,
    int? ExpenseId,
    int? ContractId,
    int DocumentTypeId,
    string DocumentTypeNameAr,
    string? PartyFullNameAr,
    string Title,
    string StoragePath,
    string? ContentType,
    long? SizeBytes,
    string? Sha256,
    DateTime? IssuedOn,
    DateTime? ExpiresOn,
    string? Notes,
    DateTime UploadedAt,
    int? UploadedBy);

public sealed record DocumentPageDto(
    IReadOnlyList<DocumentDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateDocumentRequest(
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

public sealed record UpdateDocumentRequest(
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

public sealed record TenantSettingsDto(
    int Id,
    string CompanyNameAr,
    string? CompanyNameEn,
    string? TaxRegistrationNo,
    string? CommercialRegistrationNo,
    string? NationalAddress,
    string? Phone,
    string? Email,
    string CurrencyCode,
    string TimeZoneId,
    bool PricesIncludeTax,
    DateTime UpdatedAt);

public sealed record UpdateTenantSettingsRequest(
    string CompanyNameAr,
    string? CompanyNameEn,
    string? TaxRegistrationNo,
    string? CommercialRegistrationNo,
    string? NationalAddress,
    string? Phone,
    string? Email,
    string CurrencyCode,
    string TimeZoneId,
    bool PricesIncludeTax);
