namespace Marsa.Client.Features.Pricing.Models;

public sealed record DurationDto(int Id, string Code, string NameAr, int Minutes, bool IsActive);
public sealed record DurationPageDto(IReadOnlyList<DurationDto> Items, int Page, int PageSize, int Total);

public sealed record PriceListItemDto(
    int Id, int? AssetId, int? AssetTypeId, int DurationId, string DurationNameAr,
    decimal Price, decimal? OvertimeRatePerMinute,
    DateOnly? ValidFrom, DateOnly? ValidTo, bool IsActive);
public sealed record PriceListItemPageDto(IReadOnlyList<PriceListItemDto> Items, int Page, int PageSize, int Total);

public sealed record CommissionRuleDto(
    int Id, byte RecipientKind, int? AssetId, int? AssetTypeId, int? DurationId,
    byte CalcMethod, decimal Value, bool IsActive);
public sealed record CommissionRulePageDto(IReadOnlyList<CommissionRuleDto> Items, int Page, int PageSize, int Total);

public sealed record DiscountProgramDto(
    int Id, string Code, string NameAr, byte Method, decimal Value,
    DateOnly? ValidFrom, DateOnly? ValidTo, bool IsActive);
public sealed record DiscountProgramPageDto(IReadOnlyList<DiscountProgramDto> Items, int Page, int PageSize, int Total);
