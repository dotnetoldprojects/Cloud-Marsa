using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Crm.Contracts;
using Marina.Modules.Finance.Contracts;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Operations.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.Modules.Pricing.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Operations.Application.Rentals;

public sealed record GetRentalsQuery(int? Page, int? PageSize, int? AssetId, int? CustomerId, byte? Status) : IQuery<RentalPageDto>;
public sealed record GetRentalByIdQuery(int Id) : IQuery<RentalDto>;
public sealed record CreateRentalCommand(int ActorUserId, CreateRentalRequest Request) : ICommand<RentalDto>;
public sealed record CompleteRentalCommand(int ActorUserId, int Id, CompleteRentalRequest Request) : ICommand<RentalDto>;
public sealed record CancelRentalCommand(int ActorUserId, int Id, CancelRentalRequest Request) : ICommand<RentalDto>;

internal static class RentalData
{
    public static async Task<RentalDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<RentalDto>(new CommandDefinition(
            """
            SELECT Id, RentalNo, InvoiceLineId, AssetId, DriverId, CustomerId, DurationId,
                   RentedAt, StartAt, PlannedEndAt, ActualEndAt, Status, Notes, CreatedAt, CreatedBy
            FROM ops.Rentals
            WHERE Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));
}

internal sealed class GetRentalsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetRentalsQuery, RentalPageDto>
{
    public async Task<Result<RentalPageDto>> Handle(GetRentalsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = OperationsData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.AssetId is { } aId) { conditions.Add("AssetId = @AssetId"); parameters.Add("AssetId", aId); }
        if (query.CustomerId is { } cId) { conditions.Add("CustomerId = @CustomerId"); parameters.Add("CustomerId", cId); }
        if (query.Status is { } st) { conditions.Add("Status = @Status"); parameters.Add("Status", st); }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Rentals" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var items = (await connection.QueryAsync<RentalDto>(new CommandDefinition(
            $"""
             SELECT Id, RentalNo, InvoiceLineId, AssetId, DriverId, CustomerId, DurationId,
                    RentedAt, StartAt, PlannedEndAt, ActualEndAt, Status, Notes, CreatedAt, CreatedBy
             FROM ops.Rentals
             {whereSql}
             ORDER BY StartAt DESC, Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<RentalPageDto>.Success(new RentalPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetRentalByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetRentalByIdQuery, RentalDto>
{
    public async Task<Result<RentalDto>> Handle(GetRentalByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var dto = await RentalData.LoadAsync(connection, null, query.Id, ct);
        return dto is null
            ? Result<RentalDto>.Failure(OperationsData.NotFound("RENTAL_NOT_FOUND", "الإيجار غير موجود."))
            : Result<RentalDto>.Success(dto);
    }
}

internal sealed class CreateRentalHandler(
    IUnitOfWork unitOfWork,
    IDocumentSequenceService sequences,
    IFleetDirectory fleetDirectory,
    ICrmDirectory crmDirectory,
    IPlatformDirectory platformDirectory,
    IPriceResolver priceResolver,
    IBillingService billingService,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateRentalCommand, RentalDto>
{
    public async Task<Result<RentalDto>> Handle(CreateRentalCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var asset = await fleetDirectory.FindAssetAsync(req.AssetId, ct);
        if (asset is null || !asset.IsOperated || asset.Status != 1)
            return Result<RentalDto>.Failure(OperationsData.Validation("الأصل غير موجود أو غير متاح للتشغيل."));

        if (await crmDirectory.FindCustomerAsync(req.CustomerId, ct) is null)
            return Result<RentalDto>.Failure(OperationsData.Validation("العميل غير موجود."));

        if (req.DriverId is { } dId)
        {
            var driver = await fleetDirectory.FindDriverAsync(dId, ct);
            if (driver is null || !driver.IsActive)
                return Result<RentalDto>.Failure(OperationsData.Validation("السائق غير موجود أو غير نشط."));
        }

        var duration = await priceResolver.FindDurationAsync(req.DurationId, ct);
        if (duration is null || !duration.IsActive)
            return Result<RentalDto>.Failure(OperationsData.Validation("المدة غير موجودة أو غير مفعلة."));

        var now = clock.UtcNow;
        var startAt = req.StartAt ?? now;
        var plannedEndAt = startAt.AddMinutes(duration.Minutes);
        var onDate = DateOnly.FromDateTime(startAt);

        var resolvedPrice = await priceResolver.ResolveAssetPriceAsync(asset.Id, asset.AssetTypeId, duration.Id, onDate, ct);
        if (resolvedPrice is null)
            return Result<RentalDto>.Failure(OperationsData.Validation("لا يوجد سعر محدد لهذا الأصل وهذه المدة."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT Id FROM ops.Assets WITH (UPDLOCK, HOLDLOCK) WHERE Id = @AssetId",
            new { req.AssetId }, transaction, cancellationToken: ct));

        var conflict = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.Rentals WHERE AssetId = @AssetId AND Status IN (1, 2) AND StartAt < @PlannedEndAt AND PlannedEndAt > @StartAt",
            new { req.AssetId, StartAt = startAt, PlannedEndAt = plannedEndAt }, transaction, cancellationToken: ct));
        if (conflict > 0)
            return Result<RentalDto>.Failure(OperationsData.Conflict("ASSET_TIME_CONFLICT", "الأصل مؤجر في نفس الفترة."));

        decimal vatPercent = 0m;
        if (req.TaxRateId is { } trId)
        {
            var tr = (await platformDirectory.GetTaxRatesAsync(ct)).FirstOrDefault(t => t.Id == trId);
            if (tr is null) return Result<RentalDto>.Failure(OperationsData.Validation("فئة الضريبة غير موجودة."));
            vatPercent = tr.RatePercent;
        }
        var settings = await platformDirectory.GetTenantSettingsAsync(ct);

        var invoice = await billingService.CreateAndIssueInvoiceAsync(
            command.ActorUserId,
            new CreateInvoiceInternalRequest(asset.DepartmentId, req.CustomerId, null, req.Notes,
            [
                new CreateInvoiceLineInternalRequest(
                    2, null, null, null, resolvedPrice.PriceListItemId, duration.Minutes,
                    null, null, $"إيجار {asset.Name} - {duration.NameAr}",
                    1m, resolvedPrice.Amount, req.DiscountProgramId, 0m, req.TaxRateId, vatPercent,
                    settings?.PricesIncludeTax ?? false)
            ]), ct);

        if (invoice.IsFailure)
            return Result<RentalDto>.Failure(invoice.Error);

        var lineId = invoice.Value.Lines[0].Id;
        var (rentalNo, _) = await sequences.NextAsync("RENTAL", ct);

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.Rentals
                (RentalNo, InvoiceLineId, AssetId, DriverId, CustomerId, DurationId, RentedAt, StartAt, PlannedEndAt, Status, Notes, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES
                (@RentalNo, @InvoiceLineId, @AssetId, @DriverId, @CustomerId, @DurationId, @RentedAt, @StartAt, @PlannedEndAt, 2, @Notes, @CreatedBy)
            """,
            new
            {
                RentalNo = rentalNo,
                InvoiceLineId = lineId,
                req.AssetId,
                req.DriverId,
                req.CustomerId,
                req.DurationId,
                RentedAt = now,
                StartAt = startAt,
                PlannedEndAt = plannedEndAt,
                Notes = OperationsData.NormalizeOptional(req.Notes),
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE fin.InvoiceLines SET RentalId = @RentalId WHERE Id = @LineId",
            new { RentalId = id, LineId = lineId }, transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "Rental", id.ToString(),
            $"إنشاء إيجار رقم {rentalNo}", ct);

        var created = await RentalData.LoadAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created rental could not be reloaded.");
        return Result<RentalDto>.Success(created);
    }
}

internal sealed class CompleteRentalHandler(IUnitOfWork unitOfWork, IClock clock, IAuditLogWriter auditLog)
    : ICommandHandler<CompleteRentalCommand, RentalDto>
{
    public async Task<Result<RentalDto>> Handle(CompleteRentalCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await RentalData.LoadAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<RentalDto>.Failure(OperationsData.NotFound("RENTAL_NOT_FOUND", "الإيجار غير موجود."));
        if (existing.Status is not (1 or 2))
            return Result<RentalDto>.Failure(OperationsData.Conflict("INVALID_RENTAL_STATUS", "الإيجار منتهي أو ملغي بالفعل."));

        var actualEndAt = command.Request.ActualEndAt ?? clock.UtcNow;
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.Rentals SET Status = 3, ActualEndAt = @ActualEndAt WHERE Id = @Id",
            new { Id = command.Id, ActualEndAt = actualEndAt }, transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Update, "Rental", command.Id.ToString(),
            $"إنهاء إيجار #{existing.RentalNo}", ct);

        var updated = await RentalData.LoadAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The completed rental could not be reloaded.");
        return Result<RentalDto>.Success(updated);
    }
}

internal sealed class CancelRentalHandler(IUnitOfWork unitOfWork, IAuditLogWriter auditLog)
    : ICommandHandler<CancelRentalCommand, RentalDto>
{
    public async Task<Result<RentalDto>> Handle(CancelRentalCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await RentalData.LoadAsync(connection, transaction, command.Id, ct);
        if (existing is null)
            return Result<RentalDto>.Failure(OperationsData.NotFound("RENTAL_NOT_FOUND", "الإيجار غير موجود."));
        if (existing.Status is 3 or 4)
            return Result<RentalDto>.Failure(OperationsData.Conflict("INVALID_RENTAL_STATUS", "الإيجار منتهي أو ملغي بالفعل."));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.Rentals SET Status = 4, Notes = COALESCE(@Notes, Notes) WHERE Id = @Id",
            new { Id = command.Id, Notes = OperationsData.NormalizeOptional(command.Request.Notes) },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Cancel, "Rental", command.Id.ToString(),
            $"إلغاء إيجار #{existing.RentalNo}", ct);

        var updated = await RentalData.LoadAsync(connection, transaction, command.Id, ct)
            ?? throw new InvalidOperationException("The cancelled rental could not be reloaded.");
        return Result<RentalDto>.Success(updated);
    }
}
