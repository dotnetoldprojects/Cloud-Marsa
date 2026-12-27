using Marina.Application.Abstractions;
using Marina.Modules.Hr.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Hr.Application.Employees.GetEmployeeById;

public sealed record GetEmployeeByIdQuery(int Id) : IQuery<EmployeeDto>;

internal sealed class GetEmployeeByIdHandler(
    IDbConnectionFactory connectionFactory,
    IPlatformDirectory platformDirectory)
    : IQueryHandler<GetEmployeeByIdQuery, EmployeeDto>
{
    public async Task<Result<EmployeeDto>> Handle(GetEmployeeByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var employee = await EmployeeData.LoadEmployeeAsync(connection, null, query.Id, platformDirectory, ct);

        return employee is null
            ? Result<EmployeeDto>.Failure(new Error("EMPLOYEE_NOT_FOUND", "الموظف غير موجود.", ErrorType.NotFound))
            : Result<EmployeeDto>.Success(employee);
    }
}
