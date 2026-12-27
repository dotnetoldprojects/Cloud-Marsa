using System.Data.Common;
using System.Globalization;
using Dapper;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application;

internal sealed record JobInfo(int Id, string NameAr);

internal static class IdentityData
{
    public const byte ActionCreate = 1;
    public const byte ActionUpdate = 2;
    public const byte ActionDelete = 3;

    private const string UserDetailSql = """
        SELECT u.Id, u.UserName, u.IsActive, u.MustChangePassword, u.LastLoginAt,
               u.EmployeeId, e.JobId, j.NameAr AS JobNameAr,
               p.FullNameAr, p.Mobile, p.Email
        FROM sec.Users u
        INNER JOIN hr.Employees e ON e.Id = u.EmployeeId
        INNER JOIN hr.Jobs j ON j.Id = e.JobId
        INNER JOIN core.Parties p ON p.Id = e.PartyId
        WHERE u.Id = @Id
        """;

    private const string UserRolesSql = """
        SELECT r.Id, r.Name, r.IsSystem
        FROM sec.Roles r
        INNER JOIN sec.UserRoles ur ON ur.RoleId = r.Id
        WHERE ur.UserId = @Id
        ORDER BY r.Name
        """;

    private const string UserDepartmentsSql = """
        SELECT d.Id, d.Code, d.NameAr
        FROM sec.UserDepartments ud
        INNER JOIN core.Departments d ON d.Id = ud.DepartmentId
        WHERE ud.UserId = @Id
        ORDER BY d.Id
        """;

    private const string UserPermissionsSql = """
        SELECT DISTINCT p.Code
        FROM sec.Permissions p
        WHERE (
                p.Id IN (
                    SELECT rp.PermissionId
                    FROM sec.RolePermissions rp
                    INNER JOIN sec.UserRoles ur ON ur.RoleId = rp.RoleId
                    WHERE ur.UserId = @Id)
                OR p.Id IN (
                    SELECT o.PermissionId
                    FROM sec.UserPermissionOverrides o
                    WHERE o.UserId = @Id AND o.IsGranted = 1)
              )
          AND NOT EXISTS (
                SELECT 1
                FROM sec.UserPermissionOverrides o2
                WHERE o2.UserId = @Id AND o2.PermissionId = p.Id AND o2.IsGranted = 0)
        ORDER BY p.Code
        """;

    private const string UserOverridesSql = """
        SELECT o.PermissionId, p.Code, o.IsGranted
        FROM sec.UserPermissionOverrides o
        INNER JOIN sec.Permissions p ON p.Id = o.PermissionId
        WHERE o.UserId = @Id
        ORDER BY p.Code
        """;

    public static async Task WriteAuditAsync(
        DbConnection connection,
        DbTransaction transaction,
        int? userId,
        byte action,
        string entityName,
        string entityId,
        string summary,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO sec.AuditLog (UserId, Action, EntityName, EntityId, Summary)
            VALUES (@UserId, @Action, @EntityName, @EntityId, @Summary)
            """,
            new
            {
                UserId = userId,
                Action = action,
                EntityName = entityName,
                EntityId = entityId,
                Summary = summary
            },
            transaction,
            cancellationToken: ct));
    }

    public static async Task<UserDetailDto?> LoadUserDetailAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int userId,
        CancellationToken ct)
    {
        var parameters = new { Id = userId };

        var row = await connection.QuerySingleOrDefaultAsync<UserDetailRow>(
            new CommandDefinition(UserDetailSql, parameters, transaction, cancellationToken: ct));
        if (row is null)
        {
            return null;
        }

        var roles = (await connection.QueryAsync<RoleRefDto>(
            new CommandDefinition(UserRolesSql, parameters, transaction, cancellationToken: ct))).AsList();

        var departments = (await connection.QueryAsync<DepartmentRefDto>(
            new CommandDefinition(UserDepartmentsSql, parameters, transaction, cancellationToken: ct))).AsList();

        var permissions = (await connection.QueryAsync<string>(
            new CommandDefinition(UserPermissionsSql, parameters, transaction, cancellationToken: ct))).AsList();

        var overrides = (await connection.QueryAsync<PermissionOverrideDto>(
            new CommandDefinition(UserOverridesSql, parameters, transaction, cancellationToken: ct))).AsList();

        return new UserDetailDto(
            row.Id,
            row.UserName,
            row.FullNameAr,
            row.Mobile,
            row.Email,
            row.EmployeeId,
            row.JobId,
            row.JobNameAr,
            row.IsActive,
            row.MustChangePassword,
            row.LastLoginAt,
            roles,
            departments,
            permissions,
            overrides);
    }

    public static async Task<Error?> EnsureRolesExistAsync(
        DbConnection connection,
        DbTransaction transaction,
        IReadOnlyList<int>? roleIds,
        CancellationToken ct)
    {
        var distinct = roleIds?.Distinct().ToList() ?? [];
        if (distinct.Count == 0)
        {
            return new Error("VALIDATION_ERROR", "يجب اختيار دور واحد على الأقل للمستخدم.", ErrorType.Validation);
        }

        var existing = (await connection.QueryAsync<int>(new CommandDefinition(
            "SELECT Id FROM sec.Roles WHERE Id IN @Ids",
            new { Ids = distinct },
            transaction,
            cancellationToken: ct))).ToHashSet();

        return existing.Count == distinct.Count
            ? null
            : new Error("ROLE_NOT_FOUND", "أحد الأدوار المختارة غير موجود.", ErrorType.Validation);
    }

    public static async Task<Error?> EnsureDepartmentsExistAsync(
        DbConnection connection,
        DbTransaction transaction,
        IReadOnlyList<int>? departmentIds,
        CancellationToken ct)
    {
        var distinct = departmentIds?.Distinct().ToList() ?? [];
        if (distinct.Count == 0)
        {
            return null;
        }

        var existing = (await connection.QueryAsync<int>(new CommandDefinition(
            "SELECT Id FROM core.Departments WHERE Id IN @Ids",
            new { Ids = distinct },
            transaction,
            cancellationToken: ct))).ToHashSet();

        return existing.Count == distinct.Count
            ? null
            : new Error("DEPARTMENT_NOT_FOUND", "أحد الأقسام المختارة غير موجود.", ErrorType.Validation);
    }

    public static async Task<JobInfo?> GetJobAsync(
        DbConnection connection,
        DbTransaction transaction,
        int jobId,
        CancellationToken ct)
    {
        return await connection.QuerySingleOrDefaultAsync<JobInfo>(new CommandDefinition(
            "SELECT Id, NameAr FROM hr.Jobs WHERE Id = @Id",
            new { Id = jobId },
            transaction,
            cancellationToken: ct));
    }

    public static async Task<JobInfo?> GetDefaultJobAsync(
        DbConnection connection,
        DbTransaction transaction,
        CancellationToken ct)
    {
        return await connection.QuerySingleOrDefaultAsync<JobInfo>(new CommandDefinition(
            """
            SELECT TOP (1) Id, NameAr
            FROM hr.Jobs
            ORDER BY CASE WHEN NameAr = N'موظف' THEN 0 ELSE 1 END, Id
            """,
            transaction: transaction,
            cancellationToken: ct));
    }

    public static async Task<RoleDto?> LoadRoleAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int roleId,
        CancellationToken ct)
    {
        var row = await connection.QuerySingleOrDefaultAsync<RoleRow>(new CommandDefinition(
            """
            SELECT r.Id, r.Name, r.IsSystem,
                   (SELECT COUNT(*) FROM sec.UserRoles ur WHERE ur.RoleId = r.Id) AS UserCount
            FROM sec.Roles r
            WHERE r.Id = @Id
            """,
            new { Id = roleId },
            transaction,
            cancellationToken: ct));

        if (row is null)
        {
            return null;
        }

        var permissions = (await connection.QueryAsync<PermissionDto>(new CommandDefinition(
            """
            SELECT p.Id, p.Code, p.Module, p.NameAr
            FROM sec.RolePermissions rp
            INNER JOIN sec.Permissions p ON p.Id = rp.PermissionId
            WHERE rp.RoleId = @Id
            ORDER BY p.Module, p.Code
            """,
            new { Id = roleId },
            transaction,
            cancellationToken: ct))).AsList();

        return new RoleDto(row.Id, row.Name, row.IsSystem, row.UserCount, permissions);
    }

    public static async Task<Error?> EnsurePermissionCodesExistAsync(
        DbConnection connection,
        DbTransaction transaction,
        IReadOnlyCollection<string> codes,
        CancellationToken ct)
    {
        if (codes.Count == 0)
        {
            return null;
        }

        var existing = (await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT Code FROM sec.Permissions WHERE Code IN @Codes",
            new { Codes = codes },
            transaction,
            cancellationToken: ct))).ToHashSet(StringComparer.Ordinal);

        var missing = codes.Where(code => !existing.Contains(code)).ToList();
        return missing.Count == 0
            ? null
            : new Error(
                "PERMISSION_NOT_FOUND",
                $"صلاحيات غير موجودة: {string.Join(", ", missing)}",
                ErrorType.Validation);
    }

    private sealed class UserDetailRow
    {
        public int Id { get; set; }

        public string UserName { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public bool MustChangePassword { get; set; }

        public DateTime? LastLoginAt { get; set; }

        public int EmployeeId { get; set; }

        public int JobId { get; set; }

        public string JobNameAr { get; set; } = string.Empty;

        public string FullNameAr { get; set; } = string.Empty;

        public string? Mobile { get; set; }

        public string? Email { get; set; }
    }

    private sealed class RoleRow
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public bool IsSystem { get; set; }

        public int UserCount { get; set; }
    }
}
