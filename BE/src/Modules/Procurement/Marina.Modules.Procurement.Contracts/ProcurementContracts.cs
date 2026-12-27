namespace Marina.Modules.Procurement.Contracts;

public static class ProcurementContracts
{
    public const string ModuleName = "Procurement";
}

public sealed record SupplierDto(
    int Id,
    int PartyId,
    string FullNameAr,
    string? Mobile,
    string? Email,
    bool PartyIsActive,
    int PaymentTermsDays,
    string? Notes,
    bool IsActive);

public sealed record SupplierPageDto(
    IReadOnlyList<SupplierDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateSupplierRequest(
    int PartyId,
    int? PaymentTermsDays,
    string? Notes,
    bool? IsActive);

public sealed record UpdateSupplierRequest(
    int? PaymentTermsDays,
    string? Notes,
    bool IsActive);

public sealed record SupplierSummaryDto(
    int Id,
    int PartyId,
    bool IsActive);

public interface IProcurementDirectory
{
    Task<SupplierSummaryDto?> FindSupplierAsync(int supplierId, CancellationToken ct = default);
}
