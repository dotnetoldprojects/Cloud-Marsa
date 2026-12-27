using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Hr.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Hr.Application.Employees.GetEmployees;

public sealed record GetEmployeesQuery(
    int? Page = 1,
    int? PageSize = 20,
    string? Search = null,
    int? JobId = null,
    int? DepartmentId = null,
    bool? ActiveOnly = null) : IQuery<EmployeePageDto>;

internal sealed class GetEmployeesHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetEmployeesQuery, EmployeePageDto>
{
    public async Task<Result<EmployeePageDto>> Handle(GetEmployeesQuery query, CancellationToken ct)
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
                return Result<EmployeePageDto>.Success(new EmployeePageDto([], page, pageSize, 0));
            }

            conditions.Add("e.PartyId IN @PartyIds");
            parameters.Add("PartyIds", partyIds.ToArray());
        }

        if (query.JobId is { } jobId)
        {
            conditions.Add("e.JobId = @JobId");
            parameters.Add("JobId", jobId);
        }

        if (query.DepartmentId is { } departmentId)
        {
            conditions.Add("e.DepartmentId = @DepartmentId");
            parameters.Add("DepartmentId", departmentId);
        }

        if (query.ActiveOnly is { } activeOnly)
        {
            conditions.Add(activeOnly ? "e.TerminationDate IS NULL" : "e.TerminationDate IS NOT NULL");
        }

        var whereSql = conditions.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", conditions);

        await using var connection = await connectionFactory.OpenAsync(ct);

        var totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM hr.Employees e" + whereSql,
            parameters,
            cancellationToken: ct));

        parameters.Add("Offset", (page - 1) * pageSize);
        parameters.Add("PageSize", pageSize);

        var rows = (await connection.QueryAsync<EmployeeRow>(new CommandDefinition(
            $"""
             SELECT e.Id, e.PartyId, e.JobId, j.NameAr AS JobNameAr, e.DepartmentId,
                    e.HireDate, e.TerminationDate, e.BaseSalary, e.Housing, e.Transportation, e.TotalSalary
             FROM hr.Employees e
             INNER JOIN hr.Jobs j ON j.Id = e.JobId
             {whereSql}
             ORDER BY e.Id DESC
             OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
             """,
            parameters,
            cancellationToken: ct))).AsList();

        var parties = await platformDirectory.GetPartiesAsync(rows.Select(row => row.PartyId).ToArray(), ct);
        var departments = await platformDirectory.GetDepartmentsAsync(
            rows.Where(row => row.DepartmentId is not null).Select(row => row.DepartmentId!.Value).ToArray(),
            ct);

        var items = rows
            .Select(row => EmployeeData.Map(
                row,
                parties.GetValueOrDefault(row.PartyId),
                row.DepartmentId is { } departmentId ? departments.GetValueOrDefault(departmentId) : null))
            .ToList();

        return Result<EmployeePageDto>.Success(new EmployeePageDto(items, page, pageSize, totalCount));
    }
}
