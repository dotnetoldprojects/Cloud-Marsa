using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.Departments.GetDepartments;

internal sealed class GetDepartmentsHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetDepartmentsQuery, IReadOnlyList<DepartmentDto>>
{
    private const string Sql = """
        SELECT Id, Code, NameAr, NameEn, IsActive
        FROM core.Departments
        ORDER BY Id
        """;

    public async Task<Result<IReadOnlyList<DepartmentDto>>> Handle(GetDepartmentsQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var items = await connection.QueryAsync<DepartmentDto>(
            new CommandDefinition(Sql, cancellationToken: ct));

        return Result<IReadOnlyList<DepartmentDto>>.Success(items.AsList());
    }
}
