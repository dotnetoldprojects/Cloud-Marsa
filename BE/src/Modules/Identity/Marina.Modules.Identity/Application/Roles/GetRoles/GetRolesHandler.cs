using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Roles.GetRoles;

public sealed record GetRolesQuery : IQuery<IReadOnlyList<RoleDto>>;

internal sealed class GetRolesHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetRolesQuery, IReadOnlyList<RoleDto>>
{
    private const string RolesSql = """
        SELECT r.Id, r.Name, r.IsSystem,
               (SELECT COUNT(*) FROM sec.UserRoles ur WHERE ur.RoleId = r.Id) AS UserCount
        FROM sec.Roles r
        ORDER BY r.Id
        """;

    private const string RolePermissionsSql = """
        SELECT rp.RoleId, p.Id, p.Code, p.Module, p.NameAr
        FROM sec.RolePermissions rp
        INNER JOIN sec.Permissions p ON p.Id = rp.PermissionId
        ORDER BY p.Module, p.Code
        """;

    public async Task<Result<IReadOnlyList<RoleDto>>> Handle(GetRolesQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);

        var roles = (await connection.QueryAsync<RoleRow>(
            new CommandDefinition(RolesSql, cancellationToken: ct))).AsList();

        var rolePermissions = (await connection.QueryAsync<RolePermissionRow>(
            new CommandDefinition(RolePermissionsSql, cancellationToken: ct))).AsList();

        var permissionsByRole = rolePermissions
            .GroupBy(row => row.RoleId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<PermissionDto>)group
                    .Select(row => new PermissionDto(row.Id, row.Code, row.Module, row.NameAr))
                    .ToList());

        IReadOnlyList<RoleDto> result = roles
            .Select(role => new RoleDto(
                role.Id,
                role.Name,
                role.IsSystem,
                role.UserCount,
                permissionsByRole.TryGetValue(role.Id, out var permissions) ? permissions : []))
            .ToList();

        return Result<IReadOnlyList<RoleDto>>.Success(result);
    }

    private sealed class RoleRow
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public bool IsSystem { get; set; }

        public int UserCount { get; set; }
    }

    private sealed class RolePermissionRow
    {
        public int RoleId { get; set; }

        public int Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Module { get; set; } = string.Empty;

        public string NameAr { get; set; } = string.Empty;
    }
}
