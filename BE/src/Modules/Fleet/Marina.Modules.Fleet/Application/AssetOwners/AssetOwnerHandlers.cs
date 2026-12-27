using System.Data.Common;
using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Fleet.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Fleet.Application.AssetOwners;

public sealed record GetAssetOwnersQuery(
    int? Page = 1,
    int? PageSize = 20,
    string? Search = null) : IQuery<AssetOwnerPageDto>;

public sealed record GetAssetOwnerByIdQuery(int Id) : IQuery<AssetOwnerDto>;

public sealed record CreateAssetOwnerCommand(int ActorUserId, CreateAssetOwnerRequest Request) : ICommand<AssetOwnerDto>;

public sealed record UpdateAssetOwnerCommand(int ActorUserId, int OwnerId, UpdateAssetOwnerRequest Request) : ICommand<AssetOwnerDto>;

internal sealed class AssetOwnerRow
{
    public int Id { get; set; }

    public int PartyId { get; set; }

    public string? Notes { get; set; }
}

internal static class AssetOwnerData
{
    public static AssetOwnerDto Map(AssetOwnerRow row, PartySummaryDto? party) =>
        new(
            row.Id,
            row.PartyId,
            party?.FullNameAr ?? string.Empty,
            party?.Mobile,
            party?.Email,
            party?.IsActive ?? false,
            row.Notes);

    public static async Task<AssetOwnerRow?> LoadRowAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int ownerId,
        CancellationToken ct) =>
        await connection.QuerySingleOrDefaultAsync<AssetOwnerRow>(new CommandDefinition(
            "SELECT Id, PartyId, Notes FROM ops.AssetOwners WHERE Id = @Id",
            new { Id = ownerId },
            transaction,
            cancellationToken: ct));

    public static async Task<AssetOwnerDto> LoadDtoAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int ownerId,
        IPlatformDirectory platformDirectory,
        CancellationToken ct)
    {
        var row = await LoadRowAsync(connection, transaction, ownerId, ct)
            ?? throw new InvalidOperationException("The asset owner could not be reloaded.");
        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);
        return Map(row, party);
    }
}

internal sealed class GetAssetOwnersHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetAssetOwnersQuery, AssetOwnerPageDto>
{
    public async Task<Result<AssetOwnerPageDto>> Handle(GetAssetOwnersQuery query, CancellationToken ct)
    {
        var (page, pageSize) = FleetData.Paging(query.Page, query.PageSize);
        var whereSql = string.Empty;
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var partyIds = await platformDirectory.SearchPartyIdsAsync(query.Search, ct);
            if (partyIds.Count == 0)
            {
                return Result<AssetOwnerPageDto>.Success(new AssetOwnerPageDto([], page, pageSize, 0));
            }

            whereSql = " WHERE PartyId IN @PartyIds";
            parameters.Add("PartyIds", partyIds.ToArray());
        }

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.AssetOwners" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<AssetOwnerRow>(new CommandDefinition(
            $"""
             SELECT Id, PartyId, Notes
             FROM ops.AssetOwners
             {whereSql}
             ORDER BY Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        var parties = await platformDirectory.GetPartiesAsync(rows.Select(row => row.PartyId).ToArray(), ct);
        var items = rows.Select(row => AssetOwnerData.Map(row, parties.GetValueOrDefault(row.PartyId))).ToList();

        return Result<AssetOwnerPageDto>.Success(new AssetOwnerPageDto(items, page, pageSize, totalCount));
    }
}

internal sealed class GetAssetOwnerByIdHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetAssetOwnerByIdQuery, AssetOwnerDto>
{
    public async Task<Result<AssetOwnerDto>> Handle(GetAssetOwnerByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var row = await AssetOwnerData.LoadRowAsync(connection, null, query.Id, ct);
        if (row is null)
        {
            return Result<AssetOwnerDto>.Failure(FleetData.NotFound("ASSET_OWNER_NOT_FOUND", "مالك الأصل غير موجود."));
        }

        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);
        return Result<AssetOwnerDto>.Success(AssetOwnerData.Map(row, party));
    }
}

internal sealed class CreateAssetOwnerHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<CreateAssetOwnerCommand, AssetOwnerDto>
{
    public async Task<Result<AssetOwnerDto>> Handle(CreateAssetOwnerCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var notesResult = FleetData.OptionalText(request.Notes, 500, "ملاحظات مالك الأصل");
        if (notesResult.Error is not null)
        {
            return Result<AssetOwnerDto>.Failure(notesResult.Error);
        }

        var party = await platformDirectory.FindPartyAsync(request.PartyId, ct);
        if (party is null)
        {
            return Result<AssetOwnerDto>.Failure(new Error(
                "PARTY_NOT_FOUND", "الشخص المحدد غير موجود.", ErrorType.Validation));
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var taken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM ops.AssetOwners WHERE PartyId = @PartyId",
            new { request.PartyId },
            transaction,
            cancellationToken: ct));
        if (taken > 0)
        {
            return Result<AssetOwnerDto>.Failure(FleetData.Conflict(
                "ASSET_OWNER_PARTY_TAKEN", "الشخص مسجل كمالك أصل بالفعل."));
        }

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "INSERT INTO ops.AssetOwners (PartyId, Notes) OUTPUT INSERTED.Id VALUES (@PartyId, @Notes)",
            new { request.PartyId, Notes = notesResult.Value },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "AssetOwner",
            id.ToString(CultureInfo.InvariantCulture),
            $"إضافة مالك أصل: {party.FullNameAr}",
            ct);

        var created = await AssetOwnerData.LoadDtoAsync(connection, transaction, id, platformDirectory, ct);
        return Result<AssetOwnerDto>.Success(created);
    }
}

internal sealed class UpdateAssetOwnerHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<UpdateAssetOwnerCommand, AssetOwnerDto>
{
    public async Task<Result<AssetOwnerDto>> Handle(UpdateAssetOwnerCommand command, CancellationToken ct)
    {
        var notesResult = FleetData.OptionalText(command.Request.Notes, 500, "ملاحظات مالك الأصل");
        if (notesResult.Error is not null)
        {
            return Result<AssetOwnerDto>.Failure(notesResult.Error);
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var row = await AssetOwnerData.LoadRowAsync(connection, transaction, command.OwnerId, ct);
        if (row is null)
        {
            return Result<AssetOwnerDto>.Failure(FleetData.NotFound("ASSET_OWNER_NOT_FOUND", "مالك الأصل غير موجود."));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ops.AssetOwners SET Notes = @Notes WHERE Id = @Id",
            new { Id = command.OwnerId, Notes = notesResult.Value },
            transaction,
            cancellationToken: ct));

        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "AssetOwner",
            command.OwnerId.ToString(CultureInfo.InvariantCulture),
            $"تعديل مالك أصل: {party?.FullNameAr ?? row.PartyId.ToString(CultureInfo.InvariantCulture)}",
            ct);

        var updated = await AssetOwnerData.LoadDtoAsync(connection, transaction, command.OwnerId, platformDirectory, ct);
        return Result<AssetOwnerDto>.Success(updated);
    }
}
