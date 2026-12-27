using System.Data.Common;
using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Crm.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Crm.Application.Customers;

public sealed record GetCustomersQuery(
    int? Page = 1,
    int? PageSize = 20,
    string? Search = null) : IQuery<CustomerPageDto>;

public sealed record GetCustomerByIdQuery(int Id) : IQuery<CustomerDto>;

public sealed record CreateCustomerCommand(int ActorUserId, CreateCustomerRequest Request) : ICommand<CustomerDto>;

public sealed record UpdateCustomerCommand(int ActorUserId, int CustomerId, UpdateCustomerRequest Request) : ICommand<CustomerDto>;

internal sealed class CustomerRow
{
    public int Id { get; set; }

    public int PartyId { get; set; }

    public string? Notes { get; set; }
}

internal static class CustomerData
{
    public static string? NormalizeNotes(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return null;
        }

        var trimmed = notes.Trim();
        return trimmed.Length > 500 ? null : trimmed;
    }

    public static CustomerDto Map(CustomerRow row, PartySummaryDto? party) =>
        new(row.Id, row.PartyId, party?.FullNameAr ?? string.Empty, party?.Mobile, party?.Email, party?.NationalId, party?.IsActive ?? false, row.Notes);

    public static async Task<CustomerRow?> LoadRowAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int customerId,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<CustomerRow>(new CommandDefinition(
            "SELECT Id, PartyId, Notes FROM crm.Customers WHERE Id = @Id",
            new { Id = customerId },
            transaction,
            cancellationToken: ct));

    public static async Task<CustomerDto> LoadDtoAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int customerId,
        IPlatformDirectory platformDirectory,
        CancellationToken ct)
    {
        var row = await LoadRowAsync(connection, transaction, customerId, ct)
            ?? throw new InvalidOperationException("The customer could not be reloaded.");
        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);
        return Map(row, party);
    }
}

internal sealed class GetCustomersHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetCustomersQuery, CustomerPageDto>
{
    public async Task<Result<CustomerPageDto>> Handle(GetCustomersQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page ?? 1);
        var pageSize = Math.Clamp(query.PageSize ?? 20, 1, 100);

        var whereSql = string.Empty;
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var partyIds = await platformDirectory.SearchPartyIdsAsync(query.Search, ct);
            if (partyIds.Count == 0)
            {
                return Result<CustomerPageDto>.Success(new CustomerPageDto([], page, pageSize, 0));
            }

            whereSql = " WHERE PartyId IN @PartyIds";
            parameters.Add("PartyIds", partyIds.ToArray());
        }

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM crm.Customers" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<CustomerRow>(new CommandDefinition(
            $"""
             SELECT Id, PartyId, Notes
             FROM crm.Customers
             {whereSql}
             ORDER BY Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        var parties = await platformDirectory.GetPartiesAsync(rows.Select(row => row.PartyId).ToArray(), ct);
        var items = rows.Select(row => CustomerData.Map(row, parties.GetValueOrDefault(row.PartyId))).ToList();

        return Result<CustomerPageDto>.Success(new CustomerPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetCustomerByIdHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetCustomerByIdQuery, CustomerDto>
{
    public async Task<Result<CustomerDto>> Handle(GetCustomerByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await CustomerData.LoadRowAsync(connection, null, query.Id, ct);
        if (row is null)
        {
            return Result<CustomerDto>.Failure(new Error("CUSTOMER_NOT_FOUND", "العميل غير موجود.", ErrorType.NotFound));
        }

        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);
        return Result<CustomerDto>.Success(CustomerData.Map(row, party));
    }
}

internal sealed class CreateCustomerHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<CreateCustomerCommand, CustomerDto>
{
    public async Task<Result<CustomerDto>> Handle(CreateCustomerCommand command, CancellationToken ct)
    {
        var request = command.Request;
        if (request.Notes is not null && request.Notes.Trim().Length > 500)
        {
            return Result<CustomerDto>.Failure(new Error(
                "VALIDATION_ERROR", "ملاحظات العميل طويلة جدًا (500 حرف كحد أقصى).", ErrorType.Validation));
        }

        var party = await platformDirectory.FindPartyAsync(request.PartyId, ct);
        if (party is null)
        {
            return Result<CustomerDto>.Failure(new Error("PARTY_NOT_FOUND", "الشخص المحدد غير موجود.", ErrorType.Validation));
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM crm.Customers WHERE PartyId = @PartyId",
            new { request.PartyId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<CustomerDto>.Failure(new Error(
                "CUSTOMER_PARTY_TAKEN", "الشخص مسجل كعميل بالفعل.", ErrorType.Conflict));
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "INSERT INTO crm.Customers (PartyId, Notes) OUTPUT INSERTED.Id VALUES (@PartyId, @Notes)",
            new { request.PartyId, Notes = CustomerData.NormalizeNotes(request.Notes) },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "Customer",
            id.ToString(CultureInfo.InvariantCulture),
            $"إضافة عميل: {party.FullNameAr}",
            ct);

        var created = await CustomerData.LoadDtoAsync(connection, transaction, id, platformDirectory, ct);
        return Result<CustomerDto>.Success(created);
    }
}

internal sealed class UpdateCustomerHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<UpdateCustomerCommand, CustomerDto>
{
    public async Task<Result<CustomerDto>> Handle(UpdateCustomerCommand command, CancellationToken ct)
    {
        var request = command.Request;
        if (request.Notes is not null && request.Notes.Trim().Length > 500)
        {
            return Result<CustomerDto>.Failure(new Error(
                "VALIDATION_ERROR", "ملاحظات العميل طويلة جدًا (500 حرف كحد أقصى).", ErrorType.Validation));
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var row = await CustomerData.LoadRowAsync(connection, transaction, command.CustomerId, ct);
        if (row is null)
        {
            return Result<CustomerDto>.Failure(new Error("CUSTOMER_NOT_FOUND", "العميل غير موجود.", ErrorType.NotFound));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE crm.Customers SET Notes = @Notes WHERE Id = @Id",
            new { Id = command.CustomerId, Notes = CustomerData.NormalizeNotes(request.Notes) },
            transaction,
            cancellationToken: ct));

        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "Customer",
            command.CustomerId.ToString(CultureInfo.InvariantCulture),
            $"تعديل بيانات عميل: {party?.FullNameAr ?? row.PartyId.ToString(CultureInfo.InvariantCulture)}",
            ct);

        var updated = await CustomerData.LoadDtoAsync(connection, transaction, command.CustomerId, platformDirectory, ct);
        return Result<CustomerDto>.Success(updated);
    }
}
