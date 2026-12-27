using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Permissions.GetPermissions;

public sealed record GetPermissionsQuery : IQuery<IReadOnlyList<PermissionDto>>;

internal sealed class GetPermissionsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetPermissionsQuery, IReadOnlyList<PermissionDto>>
{
    private const string Sql = """
        SELECT Id, Code, Module, NameAr
        FROM sec.Permissions
        ORDER BY Module, Code
        """;

    public async Task<Result<IReadOnlyList<PermissionDto>>> Handle(GetPermissionsQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var items = await connection.QueryAsync<PermissionDto>(
            new CommandDefinition(Sql, cancellationToken: ct));

        return Result<IReadOnlyList<PermissionDto>>.Success(items.AsList());
    }
}
