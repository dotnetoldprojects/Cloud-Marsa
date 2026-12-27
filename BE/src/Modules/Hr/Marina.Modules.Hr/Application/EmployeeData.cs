using System.Data.Common;
using Dapper;
using Marina.Modules.Hr.Contracts;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Hr.Application;

internal sealed class EmployeeRow
{
    public int Id { get; set; }

    public int PartyId { get; set; }

    public int JobId { get; set; }

    public string JobNameAr { get; set; } = string.Empty;

    public int? DepartmentId { get; set; }

    public DateTime? HireDate { get; set; }

    public DateTime? TerminationDate { get; set; }

    public decimal BaseSalary { get; set; }

    public decimal Housing { get; set; }

    public decimal Transportation { get; set; }

    public decimal TotalSalary { get; set; }
}

internal static class EmployeeData
{
    private const string SelectSql = """
        SELECT e.Id, e.PartyId, e.JobId, j.NameAr AS JobNameAr, e.DepartmentId,
               e.HireDate, e.TerminationDate, e.BaseSalary, e.Housing, e.Transportation, e.TotalSalary
        FROM hr.Employees e
        INNER JOIN hr.Jobs j ON j.Id = e.JobId
        """;

    public static async Task<EmployeeDto?> LoadEmployeeAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int employeeId,
        IPlatformDirectory platformDirectory,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleOrDefaultAsync<EmployeeRow>(new CommandDefinition(
            SelectSql + " WHERE e.Id = @Id",
            new { Id = employeeId },
            transaction,
            cancellationToken: ct));
        if (row is null)
        {
            return null;
        }

        var party = await platformDirectory.FindPartyAsync(row.PartyId, ct);
        var department = row.DepartmentId is { } departmentId
            ? await platformDirectory.FindDepartmentAsync(departmentId, ct)
            : null;

        return Map(row, party, department);
    }

    public static EmployeeDto Map(
        EmployeeRow row,
        PartySummaryDto? party,
        DepartmentDto? department) =>
        new(
            row.Id,
            row.PartyId,
            party?.FullNameAr ?? string.Empty,
            party?.Mobile,
            party?.Email,
            row.JobId,
            row.JobNameAr,
            row.DepartmentId,
            department?.NameAr,
            row.HireDate,
            row.TerminationDate,
            row.BaseSalary,
            row.Housing,
            row.Transportation,
            row.TotalSalary,
            row.TerminationDate is null);

    public static Result<(decimal BaseSalary, decimal Housing, decimal Transportation)> ValidateMoney(
        decimal? baseSalary,
        decimal? housing,
        decimal? transportation)
    {
        const decimal max = 999_999_999_999.99m;

        var values = new[] { baseSalary ?? 0m, housing ?? 0m, transportation ?? 0m };
        foreach (var value in values)
        {
            if (value < 0 || value > max)
            {
                return Result<(decimal, decimal, decimal)>.Failure(new Error(
                    "VALIDATION_ERROR",
                    "قيمة الراتب أو البدلات لازم تكون رقمًا موجبًا (حتى 999,999,999,999.99).",
                    ErrorType.Validation));
            }
        }

        return Result<(decimal, decimal, decimal)>.Success((
            decimal.Round(values[0], 2, MidpointRounding.AwayFromZero),
            decimal.Round(values[1], 2, MidpointRounding.AwayFromZero),
            decimal.Round(values[2], 2, MidpointRounding.AwayFromZero)));
    }

    public static Error? ValidateDates(DateTime? hireDate, DateTime? terminationDate)
    {
        if ((hireDate is not null && (hireDate.Value.Year < 1900 || hireDate.Value.Year > 2200)) ||
            (terminationDate is not null && (terminationDate.Value.Year < 1900 || terminationDate.Value.Year > 2200)))
        {
            return new Error("VALIDATION_ERROR", "تاريخ التعيين أو انتهاء الخدمة غير صحيح.", ErrorType.Validation);
        }

        if (hireDate is not null && terminationDate is not null && terminationDate.Value.Date < hireDate.Value.Date)
        {
            return new Error("TERMINATION_BEFORE_HIRE", "تاريخ انتهاء الخدمة لا يمكن أن يكون قبل تاريخ التعيين.", ErrorType.Validation);
        }

        return null;
    }
}
