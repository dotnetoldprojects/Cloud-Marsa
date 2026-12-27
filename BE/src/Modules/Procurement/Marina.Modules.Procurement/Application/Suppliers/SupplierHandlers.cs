using System.Data.Common;
using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.Modules.Procurement.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Procurement.Application.Suppliers;

public sealed record GetSuppliersQuery(
    int? Page = 1,
    int? PageSize = 20,
    string? Search = null,
    bool? IsActive = null) : IQuery<SupplierPageDto>;

public sealed record GetSupplierByIdQuery(int Id) : IQuery<SupplierDto>;

public sealed record CreateSupplierCommand(int ActorUserId, CreateSupplierRequest Request) : ICommand<SupplierDto>;

public sealed record UpdateSupplierCommand(int ActorUserId, int SupplierId, UpdateSupplierRequest Request) : ICommand<SupplierDto>;

internal sealed class SupplierRow
{
    public int Id { get; set; }

    public int PartyId { get; set; }

    public int PaymentTermsDays { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; }
}

internal static class SupplierData
{
    public const int MaxPaymentTermsDays = 3650;

    public static Result<(int PaymentTermsDays, string? Notes)> Validate(int? paymentTermsDays, string? notes)
    {
        var days = paymentTermsDays ?? 0;
        if (days is < 0 or > MaxPaymentTermsDays)
        {
            return Result<(int, string?)>.Failure(new Error(
                "VALIDATION_ERROR",
                $"مدة السداد لازم تكون بين 0 و{MaxPaymentTermsDays} يوم.",
                ErrorType.Validation));
        }

        string? normalizedNotes = null;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            normalizedNotes = notes.Trim();
            if (normalizedNotes.Length > 500)
            {
                return Result<(int, string?)>.Failure(new Error(
                    "VALIDATION_ERROR", "ملاحظات المورد طويلة جدًا (500 حرف كحد أقصى).", ErrorType.Validation));
            }
        }

        return Result<(int, string?)>.Success((days, normalizedNotes));
    }

    public static SupplierDto Map(SupplierRow row, PartySummaryDto? party) =>
        new(
            row.Id,
            row.PartyId,
            party?.FullNameAr ?? string.Empty,
            party?.Mobile,
            party?.Email,
            party?.IsActive ?? false,
            row.PaymentTermsDays,
            row.Notes,
            row.IsActive);

    public static async Task<SupplierRow?> LoadRowAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int supplierId,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<SupplierRow>(new CommandDefinition(
            "SELECT Id, PartyId, PaymentTermsDays, Notes, IsActive FROM [proc].Suppliers WHERE Id = @Id",
            new { Id = supplierId },
            transaction,
            cancellationToken: ct));

    public static async Task<SupplierDto> LoadDtoAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int supplierId,
        IPlatformDirectory platformDirectory,
        CancellationToken ct)
    {
        var row = await LoadRowAsync(connection, transaction, supplierId, ct)
            ?? throw new InvalidOperationException("The supplier could not be reloaded.");
        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);
        return Map(row, party);
    }
}

internal sealed class GetSuppliersHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetSuppliersQuery, SupplierPageDto>
{
    public async Task<Result<SupplierPageDto>> Handle(GetSuppliersQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page ?? 1);
        var pageSize = Math.Clamp(query.PageSize ?? 20, 1, 100);

        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var partyIds = await platformDirectory.SearchPartyIdsAsync(query.Search, ct);
            if (partyIds.Count == 0)
            {
                return Result<SupplierPageDto>.Success(new SupplierPageDto([], page, pageSize, 0));
            }

            conditions.Add("PartyId IN @PartyIds");
            parameters.Add("PartyIds", partyIds.ToArray());
        }

        if (query.IsActive is { } isActive)
        {
            conditions.Add("IsActive = @IsActive");
            parameters.Add("IsActive", isActive);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM [proc].Suppliers" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<SupplierRow>(new CommandDefinition(
            $"""
             SELECT Id, PartyId, PaymentTermsDays, Notes, IsActive
             FROM [proc].Suppliers
             {whereSql}
             ORDER BY Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        var parties = await platformDirectory.GetPartiesAsync(rows.Select(row => row.PartyId).ToArray(), ct);
        var items = rows.Select(row => SupplierData.Map(row, parties.GetValueOrDefault(row.PartyId))).ToList();

        return Result<SupplierPageDto>.Success(new SupplierPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetSupplierByIdHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetSupplierByIdQuery, SupplierDto>
{
    public async Task<Result<SupplierDto>> Handle(GetSupplierByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await SupplierData.LoadRowAsync(connection, null, query.Id, ct);
        if (row is null)
        {
            return Result<SupplierDto>.Failure(new Error("SUPPLIER_NOT_FOUND", "المورد غير موجود.", ErrorType.NotFound));
        }

        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);
        return Result<SupplierDto>.Success(SupplierData.Map(row, party));
    }
}

internal sealed class CreateSupplierHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<CreateSupplierCommand, SupplierDto>
{
    public async Task<Result<SupplierDto>> Handle(CreateSupplierCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = SupplierData.Validate(request.PaymentTermsDays, request.Notes);
        if (validation.IsFailure)
        {
            return Result<SupplierDto>.Failure(validation.Error);
        }

        var party = await platformDirectory.FindPartyAsync(request.PartyId, ct);
        if (party is null)
        {
            return Result<SupplierDto>.Failure(new Error("PARTY_NOT_FOUND", "الشخص المحدد غير موجود.", ErrorType.Validation));
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM [proc].Suppliers WHERE PartyId = @PartyId",
            new { request.PartyId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<SupplierDto>.Failure(new Error(
                "SUPPLIER_PARTY_TAKEN", "الشخص مسجل كمورد بالفعل.", ErrorType.Conflict));
        }

        var (paymentTermsDays, notes) = validation.Value;
        var isActive = request.IsActive ?? true;

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO [proc].Suppliers (PartyId, PaymentTermsDays, Notes, IsActive)
            OUTPUT INSERTED.Id
            VALUES (@PartyId, @PaymentTermsDays, @Notes, @IsActive)
            """,
            new { request.PartyId, PaymentTermsDays = paymentTermsDays, Notes = notes, IsActive = isActive },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "Supplier",
            id.ToString(CultureInfo.InvariantCulture),
            $"إضافة مورد: {party.FullNameAr}",
            ct);

        var created = await SupplierData.LoadDtoAsync(connection, transaction, id, platformDirectory, ct);
        return Result<SupplierDto>.Success(created);
    }
}

internal sealed class UpdateSupplierHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<UpdateSupplierCommand, SupplierDto>
{
    public async Task<Result<SupplierDto>> Handle(UpdateSupplierCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var validation = SupplierData.Validate(request.PaymentTermsDays, request.Notes);
        if (validation.IsFailure)
        {
            return Result<SupplierDto>.Failure(validation.Error);
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var row = await SupplierData.LoadRowAsync(connection, transaction, command.SupplierId, ct);
        if (row is null)
        {
            return Result<SupplierDto>.Failure(new Error("SUPPLIER_NOT_FOUND", "المورد غير موجود.", ErrorType.NotFound));
        }

        var (paymentTermsDays, notes) = validation.Value;

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE [proc].Suppliers
            SET PaymentTermsDays = @PaymentTermsDays, Notes = @Notes, IsActive = @IsActive
            WHERE Id = @Id
            """,
            new { Id = command.SupplierId, PaymentTermsDays = paymentTermsDays, Notes = notes, IsActive = request.IsActive },
            transaction,
            cancellationToken: ct));

        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "Supplier",
            command.SupplierId.ToString(CultureInfo.InvariantCulture),
            $"تعديل بيانات مورد: {party?.FullNameAr ?? row.PartyId.ToString(CultureInfo.InvariantCulture)}",
            ct);

        var updated = await SupplierData.LoadDtoAsync(connection, transaction, command.SupplierId, platformDirectory, ct);
        return Result<SupplierDto>.Success(updated);
    }
}
