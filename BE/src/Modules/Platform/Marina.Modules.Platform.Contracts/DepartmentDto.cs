namespace Marina.Modules.Platform.Contracts;

public sealed record DepartmentDto(
    int Id,
    string Code,
    string NameAr,
    string? NameEn,
    bool IsActive);

public sealed record PartySummaryDto(
    int Id,
    byte PartyKind,
    string FullNameAr,
    string? FullNameEn,
    string? NationalId,
    string? Mobile,
    string? Email,
    bool IsActive);

/// <summary>
/// Read-only access to Platform data for other modules (boundary-respecting alternative to cross-schema SQL).
/// </summary>
public interface IPlatformDirectory
{
    Task<PartySummaryDto?> FindPartyAsync(int partyId, CancellationToken ct = default);

    Task<IReadOnlyDictionary<int, PartySummaryDto>> GetPartiesAsync(
        IReadOnlyCollection<int> partyIds,
        CancellationToken ct = default);

    Task<IReadOnlyList<int>> SearchPartyIdsAsync(string search, CancellationToken ct = default);

    Task<DepartmentDto?> FindDepartmentAsync(int departmentId, CancellationToken ct = default);

    Task<IReadOnlyDictionary<int, DepartmentDto>> GetDepartmentsAsync(
        IReadOnlyCollection<int> departmentIds,
        CancellationToken ct = default);

    Task<IReadOnlyList<TaxRateDto>> GetTaxRatesAsync(CancellationToken ct = default);

    Task<TenantSettingsDto?> GetTenantSettingsAsync(CancellationToken ct = default);
}

public static class PlatformContracts
{
    public const string ModuleName = "Platform";
}
