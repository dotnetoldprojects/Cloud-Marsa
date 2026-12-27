using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Finance.Contracts;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Operations.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Operations.Application.MooringContracts;

public sealed record GetMooringContractsQuery(int? Page, int? PageSize, int? AssetId, int? OwnerId, byte? Status) : IQuery<MooringContractPageDto>;
public sealed record GetMooringContractByIdQuery(int Id) : IQuery<MooringContractDto>;
public sealed record CreateMooringContractCommand(int ActorUserId, CreateMooringContractRequest Request) : ICommand<MooringContractDto>;
public sealed record GenerateMooringInvoiceCommand(int ActorUserId, int ContractId, GenerateMooringInvoiceRequest Request) : ICommand<IssuedInvoiceResultDto>;
public sealed record TerminateMooringContractCommand(int ActorUserId, int ContractId, TerminateMooringContractRequest Request) : ICommand<MooringContractDto>;

internal static class MooringContractData
{
    public static async Task<MooringContractDto?> LoadAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction? transaction,
        int id,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<MooringContractDto>(new CommandDefinition(
            """
            SELECT Id, ContractNo, AssetId, OwnerId, IsFormal, BillingCycle, RateAmount, AgreedTotal,
                   StartDate, EndDate, Status, TerminatedAt, TerminationReason, RenewedFromContractId,
                   Notes, CreatedAt, CreatedBy
            FROM ops.MooringContracts
            WHERE Id = @Id
            """,
            new { Id = id }, transaction, cancellationToken: ct));
}

internal sealed class GetMooringContractsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetMooringContractsQuery, MooringContractPageDto>
{
    public async Task<Result<MooringContractPageDto>> Handle(GetMooringContractsQuery query, CancellationToken ct)
    {
        var (page, pageSize) = OperationsData.Paging(query.Page, query.PageSize);
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.AssetId is { } aId) { conditions.Add("AssetId = @AssetId"); parameters.Add("AssetId", aId); }
        if (query.OwnerId is { } oId) { conditions.Add("OwnerId = @OwnerId"); parameters.Add("OwnerId", oId); }
        if (query.Status is { } st) { conditions.Add("Status = @Status"); parameters.Add("Status", st); }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);
        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.MooringContracts" + whereSql, parameters, cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var items = (await connection.QueryAsync<MooringContractDto>(new CommandDefinition(
            $"""
             SELECT Id, ContractNo, AssetId, OwnerId, IsFormal, BillingCycle, RateAmount, AgreedTotal,
                    StartDate, EndDate, Status, TerminatedAt, TerminationReason, RenewedFromContractId,
                    Notes, CreatedAt, CreatedBy
             FROM ops.MooringContracts
             {whereSql}
             ORDER BY StartDate DESC, Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters, cancellationToken: ct))).AsList();

        return Result<MooringContractPageDto>.Success(new MooringContractPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetMooringContractByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetMooringContractByIdQuery, MooringContractDto>
{
    public async Task<Result<MooringContractDto>> Handle(GetMooringContractByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var dto = await MooringContractData.LoadAsync(connection, null, query.Id, ct);
        return dto is null
            ? Result<MooringContractDto>.Failure(OperationsData.NotFound("CONTRACT_NOT_FOUND", "عقد الرسو غير موجود."))
            : Result<MooringContractDto>.Success(dto);
    }
}

internal sealed class CreateMooringContractHandler(
    IUnitOfWork unitOfWork,
    IDocumentSequenceService sequences,
    IFleetDirectory fleetDirectory,
    IAuditLogWriter auditLog)
    : ICommandHandler<CreateMooringContractCommand, MooringContractDto>
{
    public async Task<Result<MooringContractDto>> Handle(CreateMooringContractCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.RateAmount < 0)
            return Result<MooringContractDto>.Failure(OperationsData.Validation("قيمة العقد لا يمكن أن تكون سالبة."));
        if (req.EndDate is { } end && end.Date < req.StartDate.Date)
            return Result<MooringContractDto>.Failure(OperationsData.Validation("تاريخ النهاية لا يسبق تاريخ البداية."));

        var billingCycle = req.BillingCycle ?? (byte)2;
        if (billingCycle is < 1 or > 5)
            return Result<MooringContractDto>.Failure(OperationsData.Validation("دورة الفوترة لازم تكون بين 1 و 5."));

        if (await fleetDirectory.FindAssetAsync(req.AssetId, ct) is null)
            return Result<MooringContractDto>.Failure(OperationsData.Validation("الأصل غير موجود."));
        if (await fleetDirectory.FindAssetOwnerAsync(req.OwnerId, ct) is null)
            return Result<MooringContractDto>.Failure(OperationsData.Validation("مالك الأصل غير موجود."));

        var (seqNo, prefix) = await sequences.NextAsync("MOORING_CONTRACT", ct);
        var contractNo = $"{prefix ?? "MC-"}{seqNo:D5}";

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO ops.MooringContracts
                (ContractNo, AssetId, OwnerId, IsFormal, BillingCycle, RateAmount, AgreedTotal,
                 StartDate, EndDate, Status, RenewedFromContractId, Notes, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES
                (@ContractNo, @AssetId, @OwnerId, @IsFormal, @BillingCycle, @RateAmount, @AgreedTotal,
                 @StartDate, @EndDate, 1, @RenewedFromContractId, @Notes, @CreatedBy)
            """,
            new
            {
                ContractNo = contractNo,
                req.AssetId,
                req.OwnerId,
                IsFormal = req.IsFormal ?? true,
                BillingCycle = billingCycle,
                RateAmount = MoneyMath.Round(req.RateAmount),
                AgreedTotal = req.AgreedTotal is { } at ? MoneyMath.Round(at) : (decimal?)null,
                StartDate = req.StartDate.Date,
                EndDate = req.EndDate?.Date,
                req.RenewedFromContractId,
                Notes = OperationsData.NormalizeOptional(req.Notes),
                CreatedBy = command.ActorUserId
            },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Create, "MooringContract", id.ToString(),
            $"إنشاء عقد رسو {contractNo}", ct);

        var created = await MooringContractData.LoadAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created mooring contract could not be reloaded.");
        return Result<MooringContractDto>.Success(created);
    }
}

internal sealed class GenerateMooringInvoiceHandler(
    IUnitOfWork unitOfWork,
    IFleetDirectory fleetDirectory,
    IPlatformDirectory platformDirectory,
    IBillingService billingService)
    : ICommandHandler<GenerateMooringInvoiceCommand, IssuedInvoiceResultDto>
{
    public async Task<Result<IssuedInvoiceResultDto>> Handle(GenerateMooringInvoiceCommand command, CancellationToken ct)
    {
        var req = command.Request;
        if (req.PeriodTo.Date < req.PeriodFrom.Date)
            return Result<IssuedInvoiceResultDto>.Failure(OperationsData.Validation("تاريخ نهاية الفترة لا يسبق البداية."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var contract = await MooringContractData.LoadAsync(connection, transaction, command.ContractId, ct);
        if (contract is null)
            return Result<IssuedInvoiceResultDto>.Failure(OperationsData.NotFound("CONTRACT_NOT_FOUND", "عقد الرسو غير موجود."));
        if (contract.Status != 1)
            return Result<IssuedInvoiceResultDto>.Failure(OperationsData.Conflict("CONTRACT_NOT_ACTIVE", "لا يمكن إصدار فاتورة إلا لعقد رسو نشط."));

        var asset = await fleetDirectory.FindAssetAsync(contract.AssetId, ct)
            ?? throw new InvalidOperationException("Asset for mooring contract not found.");

        decimal vatPercent = 0m;
        if (req.TaxRateId is { } trId)
        {
            var tr = (await platformDirectory.GetTaxRatesAsync(ct)).FirstOrDefault(t => t.Id == trId);
            if (tr is null) return Result<IssuedInvoiceResultDto>.Failure(OperationsData.Validation("فئة الضريبة غير موجودة."));
            vatPercent = tr.RatePercent;
        }
        var settings = await platformDirectory.GetTenantSettingsAsync(ct);

        return await billingService.CreateAndIssueInvoiceAsync(
            command.ActorUserId,
            new CreateInvoiceInternalRequest(
                asset.DepartmentId,
                null,
                contract.Id,
                req.Notes ?? $"استحقاق عقد رسو {contract.ContractNo}",
                [
                    new CreateInvoiceLineInternalRequest(
                        3, null, null, null, null, null,
                        req.PeriodFrom.Date, req.PeriodTo.Date,
                        $"رسوم رسو عقد {contract.ContractNo} ({req.PeriodFrom:yyyy-MM-dd} - {req.PeriodTo:yyyy-MM-dd})",
                        1m, contract.RateAmount, null, 0m, req.TaxRateId, vatPercent,
                        settings?.PricesIncludeTax ?? false)
                ]),
            ct);
    }
}

internal sealed class TerminateMooringContractHandler(
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLog)
    : ICommandHandler<TerminateMooringContractCommand, MooringContractDto>
{
    public async Task<Result<MooringContractDto>> Handle(TerminateMooringContractCommand command, CancellationToken ct)
    {
        var reason = OperationsData.NormalizeOptional(command.Request.Reason);
        if (string.IsNullOrEmpty(reason))
            return Result<MooringContractDto>.Failure(OperationsData.Validation("سبب إنهاء العقد مطلوب."));

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var existing = await MooringContractData.LoadAsync(connection, transaction, command.ContractId, ct);
        if (existing is null)
            return Result<MooringContractDto>.Failure(OperationsData.NotFound("CONTRACT_NOT_FOUND", "عقد الرسو غير موجود."));
        if (existing.Status == 3)
            return Result<MooringContractDto>.Failure(OperationsData.Conflict("CONTRACT_ALREADY_TERMINATED", "العقد منتهي بالفعل."));

        var terminatedAt = (command.Request.TerminatedAt ?? clock.UtcNow).Date;

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.MooringContracts SET Status = 3, TerminatedAt = @TerminatedAt, TerminationReason = @Reason WHERE Id = @Id",
            new { Id = command.ContractId, TerminatedAt = terminatedAt, Reason = reason },
            transaction, cancellationToken: ct));

        await auditLog.WriteAsync(command.ActorUserId, AuditActions.Cancel, "MooringContract", command.ContractId.ToString(),
            $"إنهاء عقد رسو {existing.ContractNo}: {reason}", ct);

        var updated = await MooringContractData.LoadAsync(connection, transaction, command.ContractId, ct)
            ?? throw new InvalidOperationException("The terminated mooring contract could not be reloaded.");
        return Result<MooringContractDto>.Success(updated);
    }
}
