using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Hr.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Hr.Application.Employees.UpdateEmployee;

public sealed record UpdateEmployeeCommand(int ActorUserId, int EmployeeId, UpdateEmployeeRequest Request) : ICommand<EmployeeDto>;

internal sealed class UpdateEmployeeHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory)
    : ICommandHandler<UpdateEmployeeCommand, EmployeeDto>
{
    public async Task<Result<EmployeeDto>> Handle(UpdateEmployeeCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var current = await connection.QuerySingleOrDefaultAsync<EmployeeRow>(new CommandDefinition(
            """
            SELECT e.Id, e.PartyId, e.JobId, j.NameAr AS JobNameAr, e.DepartmentId,
                   e.HireDate, e.TerminationDate, e.BaseSalary, e.Housing, e.Transportation, e.TotalSalary
            FROM hr.Employees e
            INNER JOIN hr.Jobs j ON j.Id = e.JobId
            WHERE e.Id = @Id
            """,
            new { Id = command.EmployeeId },
            transaction,
            cancellationToken: ct));
        if (current is null)
        {
            return Result<EmployeeDto>.Failure(new Error("EMPLOYEE_NOT_FOUND", "الموظف غير موجود.", ErrorType.NotFound));
        }

        var datesError = EmployeeData.ValidateDates(request.HireDate, request.TerminationDate);
        if (datesError is not null)
        {
            return Result<EmployeeDto>.Failure(datesError);
        }

        var money = EmployeeData.ValidateMoney(request.BaseSalary, request.Housing, request.Transportation);
        if (money.IsFailure)
        {
            return Result<EmployeeDto>.Failure(money.Error);
        }

        if (request.DepartmentId is { } departmentId)
        {
            var department = await platformDirectory.FindDepartmentAsync(departmentId, ct);
            if (department is null)
            {
                return Result<EmployeeDto>.Failure(new Error("DEPARTMENT_NOT_FOUND", "القسم المحدد غير موجود.", ErrorType.Validation));
            }
        }

        var jobExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM hr.Jobs WHERE Id = @Id",
            new { Id = request.JobId },
            transaction,
            cancellationToken: ct));
        if (jobExists == 0)
        {
            return Result<EmployeeDto>.Failure(new Error("JOB_NOT_FOUND", "الوظيفة المحددة غير موجودة.", ErrorType.Validation));
        }

        var (baseSalary, housing, transportation) = money.Value;

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE hr.Employees
            SET JobId = @JobId,
                DepartmentId = @DepartmentId,
                HireDate = @HireDate,
                TerminationDate = @TerminationDate,
                BaseSalary = @BaseSalary,
                Housing = @Housing,
                Transportation = @Transportation
            WHERE Id = @Id
            """,
            new
            {
                Id = command.EmployeeId,
                request.JobId,
                request.DepartmentId,
                HireDate = request.HireDate?.Date,
                TerminationDate = request.TerminationDate?.Date,
                BaseSalary = baseSalary,
                Housing = housing,
                Transportation = transportation
            },
            transaction,
            cancellationToken: ct));

        var party = await platformDirectory.FindPartyAsync(current.PartyId, ct);

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "Employee",
            command.EmployeeId.ToString(CultureInfo.InvariantCulture),
            $"تعديل موظف: {party?.FullNameAr ?? current.PartyId.ToString(CultureInfo.InvariantCulture)}",
            ct);

        var updated = await EmployeeData.LoadEmployeeAsync(connection, transaction, command.EmployeeId, platformDirectory, ct)
            ?? throw new InvalidOperationException("The updated employee could not be reloaded.");

        return Result<EmployeeDto>.Success(updated);
    }
}
