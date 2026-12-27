using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Hr.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Hr.Application.Employees.CreateEmployee;

public sealed record CreateEmployeeCommand(int ActorUserId, CreateEmployeeRequest Request) : ICommand<EmployeeDto>;

internal sealed class CreateEmployeeHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IPlatformDirectory platformDirectory,
    IClock clock)
    : ICommandHandler<CreateEmployeeCommand, EmployeeDto>
{
    public async Task<Result<EmployeeDto>> Handle(CreateEmployeeCommand command, CancellationToken ct)
    {
        var request = command.Request;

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

        var party = await platformDirectory.FindPartyAsync(request.PartyId, ct);
        if (party is null)
        {
            return Result<EmployeeDto>.Failure(new Error("PARTY_NOT_FOUND", "الشخص المحدد غير موجود.", ErrorType.Validation));
        }

        if (!party.IsActive)
        {
            return Result<EmployeeDto>.Failure(new Error("PARTY_INACTIVE", "لا يمكن إضافة موظف لشخص غير نشط.", ErrorType.Validation));
        }

        if (request.DepartmentId is { } departmentId)
        {
            var department = await platformDirectory.FindDepartmentAsync(departmentId, ct);
            if (department is null)
            {
                return Result<EmployeeDto>.Failure(new Error("DEPARTMENT_NOT_FOUND", "القسم المحدد غير موجود.", ErrorType.Validation));
            }
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var jobExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM hr.Jobs WHERE Id = @Id",
            new { Id = request.JobId },
            transaction,
            cancellationToken: ct));
        if (jobExists == 0)
        {
            return Result<EmployeeDto>.Failure(new Error("JOB_NOT_FOUND", "الوظيفة المحددة غير موجودة.", ErrorType.Validation));
        }

        var alreadyEmployee = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM hr.Employees WHERE PartyId = @PartyId",
            new { request.PartyId },
            transaction,
            cancellationToken: ct));
        if (alreadyEmployee > 0)
        {
            return Result<EmployeeDto>.Failure(new Error(
                "EMPLOYEE_PARTY_TAKEN", "الشخص مسجل كموظف بالفعل.", ErrorType.Conflict));
        }

        var (baseSalary, housing, transportation) = money.Value;
        var hireDate = (request.HireDate ?? clock.UtcNow).Date;

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO hr.Employees
                (PartyId, JobId, DepartmentId, HireDate, TerminationDate, BaseSalary, Housing, Transportation)
            OUTPUT INSERTED.Id
            VALUES
                (@PartyId, @JobId, @DepartmentId, @HireDate, @TerminationDate, @BaseSalary, @Housing, @Transportation)
            """,
            new
            {
                request.PartyId,
                request.JobId,
                request.DepartmentId,
                HireDate = hireDate,
                TerminationDate = request.TerminationDate?.Date,
                BaseSalary = baseSalary,
                Housing = housing,
                Transportation = transportation
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "Employee",
            id.ToString(CultureInfo.InvariantCulture),
            $"إضافة موظف: {party.FullNameAr}",
            ct);

        var created = await EmployeeData.LoadEmployeeAsync(connection, transaction, id, platformDirectory, ct)
            ?? throw new InvalidOperationException("The created employee could not be reloaded.");

        return Result<EmployeeDto>.Success(created);
    }
}
