using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.Parties.GetParties;

public sealed record GetPartiesQuery(
    int? Page = 1,
    int? PageSize = 20,
    string? Search = null,
    byte? PartyKind = null,
    bool? IsActive = null) : IQuery<PartyPageDto>;

internal sealed class GetPartiesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetPartiesQuery, PartyPageDto>
{
    public async Task<Result<PartyPageDto>> Handle(GetPartiesQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page ?? 1);
        var pageSize = Math.Clamp(query.PageSize ?? PlatformData.DefaultPageSize, 1, PlatformData.MaxPageSize);

        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            conditions.Add(
                "(FullNameAr LIKE @Search ESCAPE '\\' OR FullNameEn LIKE @Search ESCAPE '\\' " +
                "OR NationalId LIKE @Search ESCAPE '\\' OR Mobile LIKE @Search ESCAPE '\\' " +
                "OR Email LIKE @Search ESCAPE '\\')");
            parameters.Add("Search", "%" + PlatformData.EscapeLike(query.Search.Trim()) + "%");
        }

        if (query.PartyKind is { } partyKind)
        {
            conditions.Add("PartyKind = @PartyKind");
            parameters.Add("PartyKind", partyKind);
        }

        if (query.IsActive is { } isActive)
        {
            conditions.Add("IsActive = @IsActive");
            parameters.Add("IsActive", isActive);
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM core.Parties" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var items = (await connection.QueryAsync<PartyDto>(new CommandDefinition(
            $"""
             SELECT Id, PartyKind, FullNameAr, FullNameEn, NationalIdType, NationalId, NationalIdExpiry,
                    BirthDate, Mobile, Email, Address, TaxNumber, IsActive, CreatedAt
             FROM core.Parties
             {whereSql}
             ORDER BY Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        return Result<PartyPageDto>.Success(new PartyPageDto(items, page, pageSize, totalCount));
    }
}
