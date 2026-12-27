namespace Marina.Modules.Pricing.Contracts;

/// <summary>Public contract surface of the Pricing module. Other modules may only reference this project.</summary>
public static class PricingContracts
{
    public const string ModuleName = "Pricing";
}

// ------------------------------------------------------------------ Durations

public sealed record DurationDto(
    int Id,
    int Minutes,
    string NameAr,
    bool IsActive);

public sealed record CreateDurationRequest(
    int Minutes,
    string NameAr);

public sealed record UpdateDurationRequest(
    int Minutes,
    string NameAr);

// ---------------------------------------------------------- Service categories

public sealed record ServiceCategoryDto(
    int Id,
    string NameAr);

public sealed record CreateServiceCategoryRequest(
    string NameAr);

public sealed record UpdateServiceCategoryRequest(
    string NameAr);

// --------------------------------------------------------------- Service items

public sealed record ServiceItemDto(
    int Id,
    int? CategoryId,
    int? DepartmentId,
    byte ItemKind,
    bool CountsTowardCapacity,
    string NameAr,
    string? NameEn,
    int? TaxRateId,
    bool IsActive);

public sealed record CreateServiceItemRequest(
    int? CategoryId,
    int? DepartmentId,
    byte? ItemKind,
    bool? CountsTowardCapacity,
    string NameAr,
    string? NameEn,
    int? TaxRateId,
    bool? IsActive);

public sealed record UpdateServiceItemRequest(
    int? CategoryId,
    int? DepartmentId,
    byte? ItemKind,
    bool? CountsTowardCapacity,
    string NameAr,
    string? NameEn,
    int? TaxRateId,
    bool IsActive);

// ------------------------------------------------------------- Service item prices

public sealed record ServiceItemPriceDto(
    int Id,
    int ServiceItemId,
    int? DurationId,
    decimal Amount,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

public sealed record CreateServiceItemPriceRequest(
    int ServiceItemId,
    int? DurationId,
    decimal Amount,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

public sealed record UpdateServiceItemPriceRequest(
    int ServiceItemId,
    int? DurationId,
    decimal Amount,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

// ------------------------------------------------------------ Discount programs

public sealed record DiscountProgramDto(
    int Id,
    string NameAr,
    int? CustomerId,
    int? DepartmentId,
    byte? Method,
    decimal Value,
    DateTime ValidFrom,
    DateTime? ValidTo,
    int? RequiredPermissionId,
    bool IsActive);

public sealed record CreateDiscountProgramRequest(
    string NameAr,
    int? CustomerId,
    int? DepartmentId,
    byte? Method,
    decimal? Value,
    DateTime ValidFrom,
    DateTime? ValidTo,
    int? RequiredPermissionId,
    bool? IsActive);

public sealed record UpdateDiscountProgramRequest(
    string NameAr,
    int? CustomerId,
    int? DepartmentId,
    byte? Method,
    decimal? Value,
    DateTime ValidFrom,
    DateTime? ValidTo,
    int? RequiredPermissionId,
    bool IsActive);

// -------------------------------------------------------------------- paging DTOs

public sealed record ServiceItemPageDto(
    IReadOnlyList<ServiceItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record ServiceItemPricePageDto(
    IReadOnlyList<ServiceItemPriceDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record DiscountProgramPageDto(
    IReadOnlyList<DiscountProgramDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

// ------------------------------------------------------------ Price list items

public sealed record PriceListItemDto(
    int Id,
    int AssetTypeId,
    int? AssetId,
    int DurationId,
    decimal Amount,
    decimal? OvertimeRatePerMinute,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    DateTime CreatedAt,
    int? CreatedBy);

public sealed record PriceListItemPageDto(
    IReadOnlyList<PriceListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreatePriceListItemRequest(
    int AssetTypeId,
    int? AssetId,
    int DurationId,
    decimal Amount,
    decimal? OvertimeRatePerMinute,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

public sealed record UpdatePriceListItemRequest(
    int AssetTypeId,
    int? AssetId,
    int DurationId,
    decimal Amount,
    decimal? OvertimeRatePerMinute,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

// ------------------------------------------------------------ Commission rules

public sealed record CommissionRuleDto(
    int Id,
    byte AppliesTo,
    int? AssetTypeId,
    int? AssetId,
    int? DurationId,
    byte CalcMethod,
    decimal Value,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

public sealed record CommissionRulePageDto(
    IReadOnlyList<CommissionRuleDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateCommissionRuleRequest(
    byte AppliesTo,
    int? AssetTypeId,
    int? AssetId,
    int? DurationId,
    byte CalcMethod,
    decimal Value,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

public sealed record UpdateCommissionRuleRequest(
    byte AppliesTo,
    int? AssetTypeId,
    int? AssetId,
    int? DurationId,
    byte CalcMethod,
    decimal Value,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

// ---------------------------------------------------------- Revenue share rules

public sealed record RevenueShareRuleDto(
    int Id,
    int? AssetTypeId,
    int? AssetId,
    decimal MarinaSharePercent,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

public sealed record RevenueShareRulePageDto(
    IReadOnlyList<RevenueShareRuleDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateRevenueShareRuleRequest(
    int? AssetTypeId,
    int? AssetId,
    decimal MarinaSharePercent,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

public sealed record UpdateRevenueShareRuleRequest(
    int? AssetTypeId,
    int? AssetId,
    decimal MarinaSharePercent,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

// ------------------------------------------------------------ Cross-module resolver

public sealed record ResolvedAssetPriceDto(
    int PriceListItemId,
    decimal Amount,
    decimal? OvertimeRatePerMinute);

public sealed record ResolvedCommissionRuleDto(
    byte CalcMethod,
    decimal Value);

public interface IPriceResolver
{
    Task<ResolvedAssetPriceDto?> ResolveAssetPriceAsync(
        int assetId,
        int assetTypeId,
        int durationId,
        DateOnly onDate,
        CancellationToken ct = default);

    Task<decimal?> ResolveServiceItemPriceAsync(
        int serviceItemId,
        int? durationId,
        DateOnly onDate,
        CancellationToken ct = default);

    Task<ResolvedCommissionRuleDto?> ResolveCommissionRuleAsync(
        byte appliesTo,
        int assetId,
        int assetTypeId,
        int durationId,
        DateOnly onDate,
        CancellationToken ct = default);

    Task<decimal?> ResolveRevenueSharePercentAsync(
        int assetId,
        int assetTypeId,
        DateOnly onDate,
        CancellationToken ct = default);

    Task<DiscountProgramDto?> FindDiscountProgramAsync(
        int discountProgramId,
        CancellationToken ct = default);

    Task<DurationDto?> FindDurationAsync(
        int durationId,
        CancellationToken ct = default);
}
