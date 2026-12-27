namespace Marina.Modules.Operations.Contracts;

/// <summary>Public contract surface of the Operations module. Other modules may only reference this project.</summary>
public static class OperationsContracts
{
    public const string ModuleName = "Operations";
}

// ------------------------------------------------------------ Tickets & Companions

public sealed record TicketCompanionDto(
    int Id,
    int TicketId,
    int CustomerId,
    int? InvoiceLineId,
    DateTime CreatedAt);

public sealed record TicketDto(
    int Id,
    int TicketNo,
    int? BookingId,
    int InvoiceLineId,
    int InvoiceId,
    int InvoiceNo,
    decimal InvoiceGrandTotal,
    int AssetId,
    int? DriverId,
    int? CustomerId,
    int? DurationId,
    int PlannedMinutes,
    DateTime StartAt,
    DateTime PlannedEndAt,
    DateTime? ActualEndAt,
    byte Status,
    DateTime? CancelledAt,
    int? CancelledBy,
    string? CancelReason,
    string? Notes,
    DateTime CreatedAt,
    int? CreatedBy,
    IReadOnlyList<TicketCompanionDto> Companions);

public sealed record TicketPageDto(
    IReadOnlyList<TicketDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record TicketServiceLineRequest(
    int ServiceItemId,
    decimal Quantity,
    int? DiscountProgramId);

public sealed record CreateTicketRequest(
    int? BookingId,
    int AssetId,
    int? DriverId,
    int? CustomerId,
    int DurationId,
    DateTime? StartAt,
    int? DiscountProgramId,
    int? TaxRateId,
    string? Notes,
    IReadOnlyList<int>? CompanionCustomerIds,
    IReadOnlyList<TicketServiceLineRequest>? ServiceLines);

public sealed record CompleteTicketRequest(DateTime? ActualEndAt, int? TaxRateId);

public sealed record CancelTicketRequest(string Reason);

// ------------------------------------------------------------ Bookings

public sealed record BookingSourceDto(
    int Id,
    string Code,
    string NameAr,
    bool IsActive);

public sealed record BookingDto(
    int Id,
    int BookingNo,
    int SourceId,
    string SourceNameAr,
    string? ExternalRef,
    int? CustomerId,
    string? ContactName,
    string? ContactMobile,
    int AssetTypeId,
    int? AssetId,
    int DurationId,
    DateTime RequestedStartAt,
    short PartySize,
    decimal? QuotedAmount,
    decimal? DepositRequired,
    byte Status,
    DateTime? CancelledAt,
    int? CancelledBy,
    string? CancelReason,
    string? Notes,
    DateTime CreatedAt,
    int? CreatedBy);

public sealed record BookingPageDto(
    IReadOnlyList<BookingDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateBookingRequest(
    int SourceId,
    string? ExternalRef,
    int? CustomerId,
    string? ContactName,
    string? ContactMobile,
    int AssetTypeId,
    int? AssetId,
    int DurationId,
    DateTime RequestedStartAt,
    short? PartySize,
    decimal? DepositRequired,
    string? Notes,
    string? RawPayload);

public sealed record CancelBookingRequest(string Reason);

public sealed record CheckInBookingRequest(
    int AssetId,
    int? DriverId,
    DateTime? StartAt,
    int? DiscountProgramId,
    int? TaxRateId,
    string? Notes);

// ------------------------------------------------------------ Rentals

public sealed record RentalDto(
    int Id,
    int RentalNo,
    int? InvoiceLineId,
    int AssetId,
    int? DriverId,
    int CustomerId,
    int? DurationId,
    DateTime RentedAt,
    DateTime StartAt,
    DateTime PlannedEndAt,
    DateTime? ActualEndAt,
    byte Status,
    string? Notes,
    DateTime CreatedAt,
    int? CreatedBy);

public sealed record RentalPageDto(
    IReadOnlyList<RentalDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateRentalRequest(
    int AssetId,
    int? DriverId,
    int CustomerId,
    int DurationId,
    DateTime? StartAt,
    int? DiscountProgramId,
    int? TaxRateId,
    string? Notes);

public sealed record CompleteRentalRequest(DateTime? ActualEndAt);

public sealed record CancelRentalRequest(string? Notes);

// ------------------------------------------------------------ Mooring Contracts

public sealed record MooringContractDto(
    int Id,
    string ContractNo,
    int AssetId,
    int OwnerId,
    bool IsFormal,
    byte BillingCycle,
    decimal RateAmount,
    decimal? AgreedTotal,
    DateTime StartDate,
    DateTime? EndDate,
    byte Status,
    DateTime? TerminatedAt,
    string? TerminationReason,
    int? RenewedFromContractId,
    string? Notes,
    DateTime CreatedAt,
    int? CreatedBy);

public sealed record MooringContractPageDto(
    IReadOnlyList<MooringContractDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateMooringContractRequest(
    int AssetId,
    int OwnerId,
    bool? IsFormal,
    byte? BillingCycle,
    decimal RateAmount,
    decimal? AgreedTotal,
    DateTime StartDate,
    DateTime? EndDate,
    int? RenewedFromContractId,
    string? Notes);

public sealed record GenerateMooringInvoiceRequest(
    DateTime PeriodFrom,
    DateTime PeriodTo,
    int? TaxRateId,
    string? Notes);

public sealed record TerminateMooringContractRequest(
    DateTime? TerminatedAt,
    string Reason);
