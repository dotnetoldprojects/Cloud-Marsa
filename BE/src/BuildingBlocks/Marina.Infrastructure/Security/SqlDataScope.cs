using Dapper;
using Marina.Application.Abstractions;

namespace Marina.Infrastructure.Security;

internal sealed class SqlDataScope(IDbConnectionFactory connectionFactory) : IDataScope
{
    public async Task<IReadOnlyList<int>> GetAllowedDepartmentIdsAsync(int userId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var ids = await connection.QueryAsync<int>(new CommandDefinition(
            "SELECT DepartmentId FROM sec.UserDepartments WHERE UserId = @UserId ORDER BY DepartmentId",
            new { UserId = userId },
            cancellationToken: ct));
        return ids.AsList();
    }
}
