using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Users.GetUsers;

internal sealed class GetUsersHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetUsersQuery, IReadOnlyList<UserListItemDto>>
{
    private const string UsersSql = """
        SELECT u.Id, u.UserName, p.FullNameAr, u.IsActive, u.MustChangePassword, u.LastLoginAt
        FROM sec.Users u
        INNER JOIN hr.Employees e ON e.Id = u.EmployeeId
        INNER JOIN core.Parties p ON p.Id = e.PartyId
        ORDER BY u.Id
        """;

    private const string RolesSql = """
        SELECT ur.UserId, r.Name
        FROM sec.UserRoles ur
        INNER JOIN sec.Roles r ON r.Id = ur.RoleId
        ORDER BY r.Name
        """;

    public async Task<Result<IReadOnlyList<UserListItemDto>>> Handle(GetUsersQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);

        var users = (await connection.QueryAsync<UserListRow>(
            new CommandDefinition(UsersSql, cancellationToken: ct))).AsList();

        var roles = (await connection.QueryAsync<UserRoleRow>(
            new CommandDefinition(RolesSql, cancellationToken: ct))).AsList();

        var rolesByUser = roles
            .GroupBy(role => role.UserId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<string>)group.Select(role => role.Name).ToList());

        IReadOnlyList<UserListItemDto> items = users
            .Select(user => new UserListItemDto(
                user.Id,
                user.UserName,
                user.FullNameAr,
                user.IsActive,
                user.MustChangePassword,
                user.LastLoginAt,
                rolesByUser.TryGetValue(user.Id, out var userRoles) ? userRoles : []))
            .ToList();

        return Result<IReadOnlyList<UserListItemDto>>.Success(items);
    }

    private sealed class UserListRow
    {
        public int Id { get; set; }

        public string UserName { get; set; } = string.Empty;

        public string FullNameAr { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public bool MustChangePassword { get; set; }

        public DateTime? LastLoginAt { get; set; }
    }

    private sealed class UserRoleRow
    {
        public int UserId { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}
