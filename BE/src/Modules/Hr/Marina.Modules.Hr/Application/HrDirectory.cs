using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Hr.Contracts;

namespace Marina.Modules.Hr.Application;

internal sealed class HrDirectory(IDbConnectionFactory connectionFactory) : IHrDirectory
{
    public async Task<EmployeeSummaryDto?> FindEmployeeAsync(int employeeId, CancellationToken ct = default)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<EmployeeSummaryDto>(new CommandDefinition(
            """
            SELECT e.Id, e.PartyId, e.JobId, j.NameAr AS JobNameAr, e.DepartmentId, e.TerminationDate
            FROM hr.Employees e
            INNER JOIN hr.Jobs j ON j.Id = e.JobId
            WHERE e.Id = @Id
            """,
            new { Id = employeeId },
            cancellationToken: ct));
    }
}
