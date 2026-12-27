using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Crm.Contracts;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Operations.Application.Tickets;
using Marina.Modules.Operations.Contracts;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Operations.Application.Bookings;

public sealed record GetBookingSourcesQuery : IQuery<IReadOnlyList<BookingSourceDto>>;
public sealed record GetBookingsQuery(int? Page, int? PageSize, byte? Status, int? SourceId) : IQuery<BookingPageDto>;
public sealed record GetBookingByIdQuery(int Id) : IQuery<BookingDto>;
public sealed record CreateBookingCommand(int ActorUserId, CreateBookingRequest Request) : ICommand<BookingDto>;
public sealed record ConfirmBookingCommand(int ActorUserId, int Id) : ICommand<BookingDto>;
public sealed record CancelBookingCommand(int ActorUserId, int Id, CancelBookingRequest Request) : ICommand<BookingDto>;
public sealed record CheckInBookingCommand(int ActorUserId, int Id, CheckInBookingRequest Request) : ICommand<TicketDto>;

internal static class BookingData
{
    public static async Task<BookingDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<BookingDto>(new CommandDefinition(
            """
            SELECT b.Id, b.BookingNo, b.SourceId, s.NameAr AS SourceNameAr, b.ExternalRef,
                   b.CustomerId, b.ContactName, b.ContactMobile, b.AssetTypeId, b.AssetId,
                   b.DurationId, b.RequestedStartAt, b.PartySize, b.QuotedAmount, b.DepositRequired,
                   b.Status, b.CancelledAt, b.CancelledBy, b.CancelReason, b.Notes, b.CreatedAt, b.CreatedBy
            FROM ops.Bookings b
            INNER JOIN ops.BookingSources s ON s.Id = b.SourceId
            WHERE b.Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));
}

internal sealed class GetBookingSourcesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetBookingSourcesQuery, IReadOnlyList<BookingSourceDto>>
{
    public async Task<Result<IReadOnlyList<BookingSourceDto>>> Handle(GetBookingSourcesQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var rows = (await connection.QueryAsync<BookingSourceDto>(new CommandDefinition(
            "SELECT Id, RTRIM(Code) AS Code, NameAr, IsActive FROM ops.BookingSources WHERE IsActive = 1 ORDER BY Id",
            cancellationToken: ct))).AsList();
        return Result<IReadOnlyList<BookingSourceDto>>.Success(rows);
    }
}

internal sealed class GetBookingsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetBookingsQuery, BookingPageDto>
{
    public async Task<Result<BookingPageDto>> Handle(GetBookingsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = OperationsData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.Status is { } status) { conditions.Add("b.Status = @Status"); parameters.Add("Status", status); }
        if (query.SourceId is { } sourceId) { conditions.Add("b.SourceId = @SourceId"); parameters.Add("SourceId", sourceId); }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Bookings b" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var items = (await connection.QueryAsync<BookingDto>(new CommandDefinition(
            $"""
             SELECT b.Id, b.BookingNo, b.SourceId, s.NameAr AS SourceNameAr, b.ExternalRef,
                    b.CustomerId, b.ContactName, b.ContactMobile, b.AssetTypeId, b.AssetId,
                    b.DurationId, b.RequestedStartAt, b.PartySize, b.QuotedAmount, b.DepositRequired,
                    b.Status, b.CancelledAt, b.CancelledBy, b.CancelReason, b.Notes, b.CreatedAt, b.CreatedBy
             FROM ops.Bookings b
             INNER JOIN ops.BookingSources s ON s.Id = b.SourceId
             {whereSql}
             ORDER BY b.RequestedStartAt DESC, b.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<BookingPageDto>.Success(new BookingPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetBookingByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetBookingByIdQuery, BookingDto>
{
    public async Task<Result<BookingDto>> Handle(GetBookingByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var dto = await BookingData.LoadAsync(connection, null, query.Id, ct);
        return dto is null
            ? Result<BookingDto>.Failure(OperationsData.NotFound("BOOKING_NOT_FOUND", "الحجز غير موجود."))
            : Result<BookingDto>.Success(dto);
    }
}

internal sealed class CreateBookingHandler(
    IUnitOfWork unitOfWork,
    IDocumentSequenceService sequences,
    IFleetDirectory fleetDirectory,
    ICrmDirectory crmDirectory,
    IPriceResolver priceResolver,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateBookingCommand, BookingDto>
{
    public async Task<Result<BookingDto>> Handle(CreateBookingCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var partySize = req.PartySize ?? (short)1;
        if (partySize < 1)
            return Result<BookingDto>.Failure(OperationsData.Validation("عدد الأفراد لازم يكون 1 على الأقل."));

        if (await fleetDirectory.FindAssetTypeAsync(req.AssetTypeId, ct) is null)
            return Result<BookingDto>.Failure(OperationsData.Validation("نوع الأصل غير موجود."));

        if (req.AssetId is { } aId)
        {
            var asset = await fleetDirectory.FindAssetAsync(aId, ct);
            if (asset is null || asset.AssetTypeId != req.AssetTypeId)
                return Result<BookingDto>.Failure(OperationsData.Validation("الأصل غير موجود أو لا يتبع نوع الأصل."));
        }

        if (req.CustomerId is { } cId && await crmDirectory.FindCustomerAsync(cId, ct) is null)
            return Result<BookingDto>.Failure(OperationsData.Validation("العميل غير موجود."));

        var duration = await priceResolver.FindDurationAsync(req.DurationId, ct);
        if (duration is null || !duration.IsActive)
            return Result<BookingDto>.Failure(OperationsData.Validation("المدة غير موجودة أو غير مفعلة."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var sourceExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.BookingSources WHERE Id = @Id AND IsActive = 1",
            new { Id = req.SourceId }, transaction, cancellationToken: ct));
        if (sourceExists == 0)
            return Result<BookingDto>.Failure(OperationsData.Validation("مصدر الحجز غير موجود أو غير مفعل."));

        var extRef = OperationsData.NormalizeOptional(req.ExternalRef);
        if (extRef is not null)
        {
            var existingId = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
                "SELECT Id FROM ops.Bookings WHERE SourceId = @SourceId AND ExternalRef = @ExternalRef",
                new { req.SourceId, ExternalRef = extRef }, transaction, cancellationToken: ct));
            if (existingId is { } dupId)
            {
                var dup = await BookingData.LoadAsync(connection, transaction, dupId, ct)!;
                return Result<BookingDto>.Success(dup!);
            }
        }

        var onDate = DateOnly.FromDateTime(req.RequestedStartAt);
        var resolved = await priceResolver.ResolveAssetPriceAsync(req.AssetId ?? 0, req.AssetTypeId, req.DurationId, onDate, ct);
        var (bookingNo, _) = await sequences.NextAsync("BOOKING", ct);

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.Bookings
                (BookingNo, SourceId, ExternalRef, CustomerId, ContactName, ContactMobile,
                 AssetTypeId, AssetId, DurationId, RequestedStartAt, PartySize, QuotedAmount,
                 DepositRequired, Status, Notes, RawPayload, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES
                (@BookingNo, @SourceId, @ExternalRef, @CustomerId, @ContactName, @ContactMobile,
                 @AssetTypeId, @AssetId, @DurationId, @RequestedStartAt, @PartySize, @QuotedAmount,
                 @DepositRequired, 1, @Notes, @RawPayload, @CreatedBy)
            """,
            new
            {
                BookingNo = bookingNo,
                req.SourceId,
                ExternalRef = extRef,
                req.CustomerId,
                ContactName = OperationsData.NormalizeOptional(req.ContactName),
                ContactMobile = OperationsData.NormalizeOptional(req.ContactMobile),
                req.AssetTypeId,
                req.AssetId,
                req.DurationId,
                req.RequestedStartAt,
                PartySize = partySize,
                QuotedAmount = resolved?.Amount,
                DepositRequired = req.DepositRequired is { } d ? MoneyMath.Round(d) : (decimal?)null,
                Notes = OperationsData.NormalizeOptional(req.Notes),
                req.RawPayload,
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "Booking", id.ToString(),
            $"إنشاء حجز رقم {bookingNo}", ct);

        var created = await BookingData.LoadAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created booking could not be reloaded.");
        return Result<BookingDto>.Success(created);
    }
}

internal sealed class ConfirmBookingHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<ConfirmBookingCommand, BookingDto>
{
    public async Task<Result<BookingDto>> Handle(ConfirmBookingCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await BookingData.LoadAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<BookingDto>.Failure(OperationsData.NotFound("BOOKING_NOT_FOUND", "الحجز غير موجود."));
        if (existing.Status != 1)
            return Result<BookingDto>.Failure(OperationsData.Conflict("INVALID_BOOKING_STATUS", "لا يمكن تأكيد إلا حجز في حالة قيد الانتظار."));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.Bookings SET Status = 2 WHERE Id = @Id",
            new { Id = command.Id }, transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Approve, "Booking", command.Id.ToString(),
            $"تأكيد حجز #{existing.BookingNo}", ct);

        var updated = await BookingData.LoadAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The confirmed booking could not be reloaded.");
        return Result<BookingDto>.Success(updated);
    }
}

internal sealed class CancelBookingHandler(IUnitOfWork unitOfWork, IClock clock, IAuditLogWriter auditLog)
    : ICommandHandler<CancelBookingCommand, BookingDto>
{
    public async Task<Result<BookingDto>> Handle(CancelBookingCommand command, CancellationToken ct)
    {
        var reason = OperationsData.NormalizeOptional(command.Request.Reason);
        if (string.IsNullOrEmpty(reason))
            return Result<BookingDto>.Failure(OperationsData.Validation("سبب الإلغاء مطلوب."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await BookingData.LoadAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<BookingDto>.Failure(OperationsData.NotFound("BOOKING_NOT_FOUND", "الحجز غير موجود."));
        if (existing.Status is not (1 or 2))
            return Result<BookingDto>.Failure(OperationsData.Conflict("INVALID_BOOKING_STATUS", "لا يمكن إلغاء هذا الحجز في حالته الحالية."));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.Bookings SET Status = 4, CancelledAt = @Now, CancelledBy = @UserId, CancelReason = @Reason WHERE Id = @Id",
            new { Id = command.Id, Now = clock.UtcNow, UserId = command.ActorUserId, Reason = reason },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Cancel, "Booking", command.Id.ToString(),
            $"إلغاء حجز #{existing.BookingNo}: {reason}", ct);

        var updated = await BookingData.LoadAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The cancelled booking could not be reloaded.");
        return Result<BookingDto>.Success(updated);
    }
}

internal sealed class CheckInBookingHandler(
    IUnitOfWork unitOfWork,
    ICommandHandler<CreateTicketCommand, TicketDto> createTicketHandler,
    IAuditLogWriter auditLog)
    : ICommandHandler<CheckInBookingCommand, TicketDto>
{
    public async Task<Result<TicketDto>> Handle(CheckInBookingCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var booking = await BookingData.LoadAsync(connection, transaction, command.Id, ct);
        if (booking is null)
            return Result<TicketDto>.Failure(OperationsData.NotFound("BOOKING_NOT_FOUND", "الحجز غير موجود."));
        if (booking.Status is not (1 or 2))
            return Result<TicketDto>.Failure(OperationsData.Conflict("INVALID_BOOKING_STATUS", "لا يمكن تسجيل حضور هذا الحجز في حالته الحالية."));

        var req = command.Request;
        var ticketResult = await createTicketHandler.Handle(new CreateTicketCommand(
            command.ActorUserId,
            new CreateTicketRequest(
                booking.Id,
                req.AssetId,
                req.DriverId,
                booking.CustomerId,
                booking.DurationId,
                req.StartAt,
                req.DiscountProgramId,
                req.TaxRateId,
                req.Notes ?? booking.Notes,
                null,
                null)), ct);

        if (ticketResult.IsFailure)
            return ticketResult;

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.Bookings SET Status = 3 WHERE Id = @Id",
            new { Id = command.Id }, transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "Booking", command.Id.ToString(),
            $"تسجيل حضور حجز #{booking.BookingNo} وإصدار تذكرة #{ticketResult.Value.TicketNo}", ct);

        return ticketResult;
    }
}
