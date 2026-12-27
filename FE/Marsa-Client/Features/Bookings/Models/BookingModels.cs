namespace Marsa.Client.Features.Bookings.Models;

public sealed record BookingDto(
    int Id, int BookingNo, int SourceId, string SourceNameAr, string? ExternalRef,
    int? CustomerId, string? ContactName, string? ContactMobile,
    int? AssetTypeId, int? AssetId, int? DurationId,
    DateTime? RequestedStartAt, int? PartySize, decimal? QuotedAmount, decimal? DepositRequired,
    byte Status, DateTime? CancelledAt, string? CancelReason, string? Notes,
    DateTime CreatedAt, int? CreatedBy);

public sealed record BookingPageDto(IReadOnlyList<BookingDto> Items, int Page, int PageSize, int Total);

public sealed record CreateBookingRequest(
    int SourceId, int? CustomerId, string? ContactName, string? ContactMobile,
    int? AssetTypeId, int? AssetId, int? DurationId,
    DateTime? RequestedStartAt, int? PartySize, decimal? QuotedAmount, decimal? DepositRequired, string? Notes);
