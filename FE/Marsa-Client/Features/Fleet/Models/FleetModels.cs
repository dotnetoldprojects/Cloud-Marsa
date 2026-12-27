namespace Marsa.Client.Features.Fleet.Models;

public sealed record AssetDto(
    int Id, string Code, string Name, int AssetTypeId, string AssetTypeNameAr,
    int DepartmentId, string? RegistrationNo, string? ChassisNo,
    byte Status, bool IsOperated, bool RequiresDriver, bool AllowsCompanions,
    string? Notes, DateTime CreatedAt);

public sealed record AssetPageDto(IReadOnlyList<AssetDto> Items, int Page, int PageSize, int Total);
