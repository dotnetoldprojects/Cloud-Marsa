namespace Marina.Modules.Fleet.Contracts;

/// <summary>Public contract surface of the Fleet module. Other modules may only reference this project.</summary>
public static class FleetContracts
{
    public const string ModuleName = "Fleet";
}

// ---------------------------------------------------------------- Asset types

public sealed record AssetTypeDto(
    int Id,
    int DepartmentId,
    string? DepartmentNameAr,
    string Code,
    string NameAr,
    string? NameEn,
    int? DefaultCapacity,
    bool RequiresDriver,
    bool AllowsCompanions,
    bool IsActive);

public sealed record CreateAssetTypeRequest(
    int DepartmentId,
    string Code,
    string NameAr,
    string? NameEn,
    int? DefaultCapacity,
    bool? RequiresDriver,
    bool? AllowsCompanions,
    bool? IsActive);

public sealed record UpdateAssetTypeRequest(
    int DepartmentId,
    string Code,
    string NameAr,
    string? NameEn,
    int? DefaultCapacity,
    bool? RequiresDriver,
    bool? AllowsCompanions,
    bool? IsActive);

// --------------------------------------------------------------------- Assets

public sealed record AssetDto(
    int Id,
    int AssetTypeId,
    string AssetTypeCode,
    string AssetTypeNameAr,
    int DepartmentId,
    string? DepartmentNameAr,
    string Name,
    string? RegistrationNo,
    string? ReferenceNo,
    decimal? LengthM,
    decimal? WidthM,
    decimal? HeightM,
    int? Capacity,
    string? EngineType,
    string? EngineNumber,
    decimal? FuelPerHour,
    DateTime? LicenseIssuedOn,
    DateTime? LicenseExpiresOn,
    TimeSpan? OperatingFrom,
    TimeSpan? OperatingTo,
    int DisplayOrder,
    byte Status,
    bool IsOperated,
    DateTime CreatedAt);

public sealed record AssetPageDto(
    IReadOnlyList<AssetDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateAssetRequest(
    int AssetTypeId,
    string Name,
    string? RegistrationNo,
    string? ReferenceNo,
    decimal? LengthM,
    decimal? WidthM,
    decimal? HeightM,
    int? Capacity,
    string? EngineType,
    string? EngineNumber,
    decimal? FuelPerHour,
    DateTime? LicenseIssuedOn,
    DateTime? LicenseExpiresOn,
    TimeSpan? OperatingFrom,
    TimeSpan? OperatingTo,
    int? DisplayOrder,
    byte? Status,
    bool? IsOperated);

public sealed record UpdateAssetRequest(
    int AssetTypeId,
    string Name,
    string? RegistrationNo,
    string? ReferenceNo,
    decimal? LengthM,
    decimal? WidthM,
    decimal? HeightM,
    int? Capacity,
    string? EngineType,
    string? EngineNumber,
    decimal? FuelPerHour,
    DateTime? LicenseIssuedOn,
    DateTime? LicenseExpiresOn,
    TimeSpan? OperatingFrom,
    TimeSpan? OperatingTo,
    int? DisplayOrder,
    byte? Status,
    bool IsOperated);

// --------------------------------------------------------------- Asset owners

public sealed record AssetOwnerDto(
    int Id,
    int PartyId,
    string FullNameAr,
    string? Mobile,
    string? Email,
    bool PartyIsActive,
    string? Notes);

public sealed record AssetOwnerPageDto(
    IReadOnlyList<AssetOwnerDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateAssetOwnerRequest(int PartyId, string? Notes);

public sealed record UpdateAssetOwnerRequest(string? Notes);

// ----------------------------------------------------------- Asset ownerships

public sealed record AssetOwnershipDto(
    int Id,
    int AssetId,
    string AssetName,
    int OwnerId,
    string OwnerNameAr,
    decimal SharePercent,
    DateTime? ContractStartDate,
    DateTime? ContractEndDate,
    DateTime? DelegationDate,
    bool IsActive);

public sealed record AssetOwnershipPageDto(
    IReadOnlyList<AssetOwnershipDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateAssetOwnershipRequest(
    int AssetId,
    int OwnerId,
    decimal? SharePercent,
    DateTime? ContractStartDate,
    DateTime? ContractEndDate,
    DateTime? DelegationDate,
    bool? IsActive);

public sealed record UpdateAssetOwnershipRequest(
    int OwnerId,
    decimal? SharePercent,
    DateTime? ContractStartDate,
    DateTime? ContractEndDate,
    DateTime? DelegationDate,
    bool? IsActive);

// --------------------------------------------------------------- Driver types

public sealed record DriverTypeDto(int Id, string Code, string NameAr);

public sealed record CreateDriverTypeRequest(string Code, string NameAr);

public sealed record UpdateDriverTypeRequest(string Code, string NameAr);

// -------------------------------------------------------------------- Drivers

public sealed record DriverDto(
    int Id,
    int PartyId,
    string FullNameAr,
    string? Mobile,
    string? Email,
    string? NationalId,
    bool PartyIsActive,
    int DriverTypeId,
    string DriverTypeNameAr,
    int? EmployeeId,
    string? LicenseNo,
    DateTime? LicenseExpiry,
    decimal CommissionPercent,
    bool IsActive);

public sealed record DriverPageDto(
    IReadOnlyList<DriverDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateDriverRequest(
    int PartyId,
    int DriverTypeId,
    int? EmployeeId,
    string? LicenseNo,
    DateTime? LicenseExpiry,
    decimal? CommissionPercent,
    bool? IsActive);

public sealed record UpdateDriverRequest(
    int DriverTypeId,
    int? EmployeeId,
    string? LicenseNo,
    DateTime? LicenseExpiry,
    decimal? CommissionPercent,
    bool? IsActive);

// ---------------------------------------------------------- Driver guarantors

public sealed record DriverGuarantorDto(
    int Id,
    int DriverId,
    string DriverNameAr,
    int GuarantorPartyId,
    string GuarantorNameAr,
    string? Relationship);

public sealed record CreateDriverGuarantorRequest(int GuarantorPartyId, string? Relationship);

// -------------------------------------------------------------- Asset drivers

public sealed record AssetDriverDto(
    int AssetId,
    string AssetName,
    int DriverId,
    string DriverNameAr,
    string DriverTypeNameAr,
    bool DriverIsActive,
    bool IsDefault);

public sealed record AssignAssetDriverRequest(int DriverId, bool? IsDefault);

public sealed record UpdateAssetDriverRequest(bool IsDefault);

// ------------------------------------------------------------ Asset movements

public sealed record AssetMovementDto(
    int Id,
    int AssetId,
    string AssetName,
    byte Direction,
    DateTime MovedAt,
    decimal? CounterReading,
    string? PersonName,
    string? Reason,
    int? RecordedBy);

public sealed record AssetMovementPageDto(
    IReadOnlyList<AssetMovementDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateAssetMovementRequest(
    int AssetId,
    byte Direction,
    DateTime? MovedAt,
    decimal? CounterReading,
    string? PersonName,
    string? Reason);

// --------------------------------------------------------- Maintenance records

public sealed record MaintenanceRecordDto(
    int Id,
    int AssetId,
    string AssetName,
    DateTime StartedOn,
    DateTime? CompletedOn,
    string? Notes,
    int? CreatedBy,
    bool IsOpen);

public sealed record MaintenanceRecordPageDto(
    IReadOnlyList<MaintenanceRecordDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateMaintenanceRecordRequest(
    int AssetId,
    DateTime? StartedOn,
    DateTime? CompletedOn,
    string? Notes);

public sealed record UpdateMaintenanceRecordRequest(
    DateTime StartedOn,
    DateTime? CompletedOn,
    string? Notes);

// ------------------------------------------------------------ Cross-module directory

public sealed record AssetTypeSummaryDto(
    int Id,
    int DepartmentId,
    string Code,
    string NameAr,
    int? DefaultCapacity,
    bool RequiresDriver,
    bool AllowsCompanions,
    bool IsActive);

public sealed record AssetSummaryDto(
    int Id,
    int AssetTypeId,
    int DepartmentId,
    string Name,
    int? Capacity,
    byte Status,
    bool IsOperated,
    bool RequiresDriver,
    bool AllowsCompanions);

public sealed record AssetOwnershipSummaryDto(
    int OwnerId,
    decimal SharePercent,
    bool IsActive);

public sealed record DriverSummaryDto(
    int Id,
    int PartyId,
    decimal CommissionPercent,
    bool IsActive);

public sealed record AssetOwnerSummaryDto(
    int Id,
    int PartyId);

public interface IFleetDirectory
{
    Task<AssetTypeSummaryDto?> FindAssetTypeAsync(int assetTypeId, CancellationToken ct = default);
    Task<AssetSummaryDto?> FindAssetAsync(int assetId, CancellationToken ct = default);
    Task<IReadOnlyList<AssetOwnershipSummaryDto>> GetActiveOwnershipsAsync(int assetId, CancellationToken ct = default);
    Task<DriverSummaryDto?> FindDriverAsync(int driverId, CancellationToken ct = default);
    Task<AssetOwnerSummaryDto?> FindAssetOwnerAsync(int ownerId, CancellationToken ct = default);
}
