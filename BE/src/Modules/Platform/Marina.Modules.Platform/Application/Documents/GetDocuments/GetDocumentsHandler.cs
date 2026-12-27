using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.Documents.GetDocuments;

public sealed record GetDocumentsQuery(
    int? Page = 1,
    int? PageSize = 20,
    int? PartyId = null,
    int? AssetId = null,
    int? ExpenseId = null,
    int? ContractId = null,
    int? DocumentTypeId = null,
    DateTime? ExpiringBefore = null,
    string? Search = null) : IQuery<DocumentPageDto>;

internal sealed class GetDocumentsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetDocumentsQuery, DocumentPageDto>
{
    public async Task<Result<DocumentPageDto>> Handle(GetDocumentsQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page ?? 1);
        var pageSize = Math.Clamp(query.PageSize ?? PlatformData.DefaultPageSize, 1, PlatformData.MaxPageSize);

        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (query.PartyId is { } partyId)
        {
            conditions.Add("d.PartyId = @PartyId");
            parameters.Add("PartyId", partyId);
        }

        if (query.AssetId is { } assetId)
        {
            conditions.Add("d.AssetId = @AssetId");
            parameters.Add("AssetId", assetId);
        }

        if (query.ExpenseId is { } expenseId)
        {
            conditions.Add("d.ExpenseId = @ExpenseId");
            parameters.Add("ExpenseId", expenseId);
        }

        if (query.ContractId is { } contractId)
        {
            conditions.Add("d.ContractId = @ContractId");
            parameters.Add("ContractId", contractId);
        }

        if (query.DocumentTypeId is { } documentTypeId)
        {
            conditions.Add("d.DocumentTypeId = @DocumentTypeId");
            parameters.Add("DocumentTypeId", documentTypeId);
        }

        if (query.ExpiringBefore is { } expiringBefore)
        {
            conditions.Add("d.ExpiresOn IS NOT NULL AND d.ExpiresOn <= @ExpiringBefore");
            parameters.Add("ExpiringBefore", expiringBefore.Date);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            conditions.Add(
                "(d.Title LIKE @Search ESCAPE '\\' OR d.StoragePath LIKE @Search ESCAPE '\\' " +
                "OR d.Notes LIKE @Search ESCAPE '\\' OR dt.NameAr LIKE @Search ESCAPE '\\' " +
                "OR p.FullNameAr LIKE @Search ESCAPE '\\')");
            parameters.Add("Search", "%" + PlatformData.EscapeLike(query.Search.Trim()) + "%");
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM core.Documents d " +
            "INNER JOIN core.DocumentTypes dt ON dt.Id = d.DocumentTypeId " +
            "LEFT JOIN core.Parties p ON p.Id = d.PartyId" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var items = (await connection.QueryAsync<DocumentDto>(new CommandDefinition(
            $"""
             {PlatformData.DocumentSelectSql}
             {whereSql}
             ORDER BY d.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        return Result<DocumentPageDto>.Success(new DocumentPageDto(items, page, pageSize, totalCount));
    }
}
