namespace Marina.Modules.Hr.Contracts;

public static class HrContracts
{
    public const string ModuleName = "Hr";
}

public sealed record JobDto(int Id, string NameAr);

public sealed record CreateJobRequest(string NameAr);

public sealed record UpdateJobRequest(string NameAr);

public sealed record EmployeeDto(
    int Id,
    int PartyId,
    string FullNameAr,
    string? Mobile,
    string? Email,
    int JobId,
    string JobNameAr,
    int? DepartmentId,
    string? DepartmentNameAr,
    DateTime? HireDate,
    DateTime? TerminationDate,
    decimal BaseSalary,
    decimal Housing,
    decimal Transportation,
    decimal TotalSalary,
    bool IsActive);

public sealed record EmployeePageDto(
    IReadOnlyList<EmployeeDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateEmployeeRequest(
    int PartyId,
    int JobId,
    int? DepartmentId,
    DateTime? HireDate,
    DateTime? TerminationDate,
    decimal? BaseSalary,
    decimal? Housing,
    decimal? Transportation);

public sealed record UpdateEmployeeRequest(
    int JobId,
    int? DepartmentId,
    DateTime? HireDate,
    DateTime? TerminationDate,
    decimal? BaseSalary,
    decimal? Housing,
    decimal? Transportation);

public sealed record EmployeeSummaryDto(
    int Id,
    int PartyId,
    int JobId,
    string JobNameAr,
    int? DepartmentId,
    DateTime? TerminationDate)
{
    public bool IsActive => TerminationDate is null;
}

/// <summary>Read-only access to Hr data for other modules (boundary-respecting alternative to cross-schema SQL).</summary>
public interface IHrDirectory
{
    Task<EmployeeSummaryDto?> FindEmployeeAsync(int employeeId, CancellationToken ct = default);
}
