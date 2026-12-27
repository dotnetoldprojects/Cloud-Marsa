using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Security;
using Marina.SharedKernel;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace Marina.Modules.Identity.Infrastructure;

/// <summary>
/// Idempotent seed step: creates the first admin (Party + Employee + User + Admin role).
/// Runs as part of tenant provisioning right after migrations.
/// </summary>
internal sealed class AdminUserSeeder(
    IOptions<AdminSeedOptions> options,
    IClock clock) : ITenantSeedStep
{
    private const string AdminJobNameAr = "مدير النظام";
    private const string AdminRoleName = "Admin";

    private readonly AdminSeedOptions _options = options.Value;

    public int Order => 100;

    public async Task SeedAsync(TenantSeedContext context, CancellationToken ct = default)
    {
        await using var connection = new SqlConnection(context.ConnectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        var exists = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                "SELECT COUNT(1) FROM sec.Users WHERE UserName = @UserName",
                new { _options.UserName },
                transaction,
                cancellationToken: ct));

        if (exists > 0)
        {
            await transaction.CommitAsync(ct);
            return;
        }

        var jobId = await connection.ExecuteScalarAsync<int?>(
            new CommandDefinition(
                "SELECT TOP (1) Id FROM hr.Jobs WHERE NameAr = @NameAr",
                new { NameAr = AdminJobNameAr },
                transaction,
                cancellationToken: ct))
            ?? throw new InvalidOperationException(
                $"Seed job '{AdminJobNameAr}' is missing. Apply the reference seed script first.");

        var roleId = await connection.ExecuteScalarAsync<int?>(
            new CommandDefinition(
                "SELECT TOP (1) Id FROM sec.Roles WHERE Name = @Name",
                new { Name = AdminRoleName },
                transaction,
                cancellationToken: ct))
            ?? throw new InvalidOperationException(
                $"Seed role '{AdminRoleName}' is missing. Apply the reference seed script first.");

        var departmentIds = (await connection.QueryAsync<int>(
            new CommandDefinition(
                "SELECT Id FROM core.Departments ORDER BY Id",
                transaction: transaction,
                cancellationToken: ct))).AsList();

        var now = clock.UtcNow;

        var partyId = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                """
                INSERT INTO core.Parties (PartyKind, FullNameAr, IsActive, CreatedAt)
                OUTPUT INSERTED.Id
                VALUES (1, @FullNameAr, 1, @Now)
                """,
                new { _options.FullNameAr, Now = now },
                transaction,
                cancellationToken: ct));

        var employeeId = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                """
                INSERT INTO hr.Employees (PartyId, JobId, DepartmentId, HireDate)
                OUTPUT INSERTED.Id
                VALUES (@PartyId, @JobId, @DepartmentId, @HireDate)
                """,
                new
                {
                    PartyId = partyId,
                    JobId = jobId,
                    DepartmentId = departmentIds.Count > 0 ? departmentIds[0] : (int?)null,
                    HireDate = now.Date
                },
                transaction,
                cancellationToken: ct));

        var userId = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                """
                INSERT INTO sec.Users
                    (EmployeeId, UserName, PasswordHash, IsActive, MustChangePassword)
                OUTPUT INSERTED.Id
                VALUES (@EmployeeId, @UserName, @PasswordHash, 1, 1)
                """,
                new
                {
                    EmployeeId = employeeId,
                    _options.UserName,
                    PasswordHash = PasswordHasher.Hash(_options.Password)
                },
                transaction,
                cancellationToken: ct));

        await connection.ExecuteAsync(
            new CommandDefinition(
                """
                INSERT INTO sec.UserRoles (UserId, RoleId)
                VALUES (@UserId, @RoleId)
                """,
                new { UserId = userId, RoleId = roleId },
                transaction,
                cancellationToken: ct));

        if (departmentIds.Count > 0)
        {
            await connection.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO sec.UserDepartments (UserId, DepartmentId)
                    SELECT @UserId, Id FROM core.Departments
                    """,
                    new { UserId = userId },
                    transaction,
                    cancellationToken: ct));
        }

        await transaction.CommitAsync(ct);
    }
}
