namespace Marsa.Client.Features.Tickets.Models;

public sealed record TicketDto(
    int Id, int TicketNo, int? BookingId,
    int InvoiceLineId, int InvoiceId, int InvoiceNo, decimal InvoiceGrandTotal,
    int AssetId, int? DriverId, int? CustomerId, int? DurationId, int PlannedMinutes,
    DateTime StartAt, DateTime PlannedEndAt, DateTime? ActualEndAt,
    byte Status, DateTime? CancelledAt, int? CancelledBy, string? CancelReason,
    string? Notes, DateTime CreatedAt, int? CreatedBy,
    IReadOnlyList<TicketCompanionDto> Companions);

public sealed record TicketCompanionDto(int Id, int TicketId, int? CustomerId, int? InvoiceLineId, DateTime CreatedAt);

public sealed record TicketPageDto(IReadOnlyList<TicketDto> Items, int Page, int PageSize, int Total);

public sealed record CreateTicketRequest(
    int AssetId,
    int DurationId,
    int? DriverId,
    int? CustomerId,
    int? BookingId,
    int? TaxRateId,
    int? DiscountProgramId,
    DateTime? StartAt,
    string? Notes,
    IReadOnlyList<int>? CompanionCustomerIds,
    IReadOnlyList<ServiceLineRequest>? ServiceLines);

public sealed record ServiceLineRequest(int ServiceItemId, decimal Quantity, int? DiscountProgramId);

public sealed record CompleteTicketRequest(DateTime? ActualEndAt, int? TaxRateId);
public sealed record CancelTicketRequest(string Reason);
