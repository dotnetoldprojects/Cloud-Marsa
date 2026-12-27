using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Users.UpdateUser;

public sealed record UpdateUserCommand(int ActorUserId, int UserId, UpdateUserRequest Request) : ICommand<UserDetailDto>;

internal sealed class UpdateUserHandler : ICommandHandler<UpdateUserCommand, UserDetailDto>
{
    public async Task<Result<UserDetailDto>> Handle(UpdateUserCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var fullNameAr = request.FullNameAr?.Trim() ?? string.Empty;
        var mobile = NormalizeOptional(request.Mobile);
        var email = NormalizeOptional(request.Email);

        if (fullNameAr.Length is 0 or > 150)
        {
            return Failure("VALIDATION_ERROR", "الاسم الكامل بالعربي مطلوب (حتى 150 حرفًا).", ErrorType.Validation);
        }

        if (mobile is { Length: > 20 })
        {
            return Failure("VALIDATION_ERROR", "رقم الموبايل طويل جدًا (20 رقمًا كحد أقصى).", ErrorType.Validation);
        }

        if (email is { Length: > 150 })
        {
            return Failure("VALIDATION_ERROR", "البريد الإلكتروني طويل جدًا (150 حرفًا كحد أقصى).", ErrorType.Validation);
        }

        var connection = _unitOfWork.Connection;
        var transaction = _unitOfWork.Transaction;

        var current = await IdentityData.LoadUserDetailAsync(connection, transaction, command.UserId, ct);
        if (current is null)
        {
            return Failure("USER_NOT_FOUND", "المستخدم غير موجود.", ErrorType.NotFound);
        }

        if (!request.IsActive && command.UserId == command.ActorUserId)
        {
            return Failure("CANNOT_DEACTIVATE_SELF", "لا يمكنك تعطيل حسابك الحالي.", ErrorType.Validation);
        }

        var roleError = await IdentityData.EnsureRolesExistAsync(connection, transaction!, request.RoleIds, ct);
        if (roleError is not null)
        {
            return Result<UserDetailDto>.Failure(roleError);
        }

        var roleIds = request.RoleIds!.Distinct().ToList();
        var departmentIds = request.DepartmentIds?.Distinct().ToList() ?? [];

        var rolesChanged = !current.Roles
            .Select(role => role.Id)
            .OrderBy(id => id)
            .SequenceEqual(roleIds.OrderBy(id => id));

        var departmentError = await IdentityData.EnsureDepartmentsExistAsync(connection, transaction!, departmentIds, ct);
        if (departmentError is not null)
        {
            return Result<UserDetailDto>.Failure(departmentError);
        }

        var jobId = current.JobId;
        if (request.JobId is { } requestedJobId)
        {
            var job = await IdentityData.GetJobAsync(connection, transaction!, requestedJobId, ct);
            if (job is null)
            {
                return Failure("JOB_NOT_FOUND", "الوظيفة المختارة غير موجودة.", ErrorType.Validation);
            }

            jobId = job.Id;
        }

        var roleNames = (await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT Name FROM sec.Roles WHERE Id IN @Ids",
            new { Ids = roleIds },
            transaction,
            cancellationToken: ct))).AsList();

        var wasActiveAdmin = current.IsActive &&
                             current.Roles.Any(role => string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase));
        var remainsActiveAdmin = request.IsActive &&
                                 roleNames.Any(name => string.Equals(name, "Admin", StringComparison.OrdinalIgnoreCase));

        if (wasActiveAdmin && !remainsActiveAdmin)
        {
            var otherActiveAdmins = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                """
                SELECT COUNT(DISTINCT u.Id)
                FROM sec.Users u
                INNER JOIN sec.UserRoles ur ON ur.UserId = u.Id
                INNER JOIN sec.Roles r ON r.Id = ur.RoleId
                WHERE r.Name = N'Admin' AND u.IsActive = 1 AND u.Id <> @UserId
                """,
                new { UserId = command.UserId },
                transaction,
                cancellationToken: ct));

            if (otherActiveAdmins == 0)
            {
                return Failure(
                    "LAST_ADMIN",
                    "لا يمكن إزالة دور مدير النظام أو تعطيل آخر مدير نظام نشط.",
                    ErrorType.Validation);
            }
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE core.Parties
            SET FullNameAr = @FullNameAr, Mobile = @Mobile, Email = @Email, IsActive = @IsActive
            WHERE Id = (SELECT PartyId FROM hr.Employees WHERE Id = @EmployeeId)
            """,
            new
            {
                FullNameAr = fullNameAr,
                Mobile = mobile,
                Email = email,
                IsActive = request.IsActive,
                current.EmployeeId
            },
            transaction,
            cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE hr.Employees
            SET JobId = @JobId, DepartmentId = @DepartmentId
            WHERE Id = @EmployeeId
            """,
            new
            {
                JobId = jobId,
                DepartmentId = departmentIds.Count > 0 ? departmentIds[0] : (int?)null,
                current.EmployeeId
            },
            transaction,
            cancellationToken: ct));

        if (request.IsActive)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE sec.Users SET IsActive = 1 WHERE Id = @Id",
                new { Id = command.UserId },
                transaction,
                cancellationToken: ct));
        }
        else
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE sec.Users
                SET IsActive = 0, TokenVersion = TokenVersion + 1, FailedLoginCount = 0, LockoutUntil = NULL
                WHERE Id = @Id
                """,
                new { Id = command.UserId },
                transaction,
                cancellationToken: ct));

            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE sec.RefreshTokens
                SET RevokedAt = SYSUTCDATETIME(), RevokeReason = 'UserDeactivated'
                WHERE UserId = @UserId AND RevokedAt IS NULL
                """,
                new { command.UserId },
                transaction,
                cancellationToken: ct));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM sec.UserRoles WHERE UserId = @UserId",
            new { command.UserId },
            transaction,
            cancellationToken: ct));

        foreach (var roleId in roleIds)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO sec.UserRoles (UserId, RoleId) VALUES (@UserId, @RoleId)",
                new { command.UserId, RoleId = roleId },
                transaction,
                cancellationToken: ct));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM sec.UserDepartments WHERE UserId = @UserId",
            new { command.UserId },
            transaction,
            cancellationToken: ct));

        foreach (var departmentId in departmentIds)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO sec.UserDepartments (UserId, DepartmentId) VALUES (@UserId, @DepartmentId)",
                new { command.UserId, DepartmentId = departmentId },
                transaction,
                cancellationToken: ct));
        }

        if (rolesChanged && request.IsActive)
        {
            // Roles changed for an active user: invalidate current access tokens immediately
            // (refresh tokens still work and will issue tokens carrying the new roles).
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE sec.Users SET TokenVersion = TokenVersion + 1 WHERE Id = @Id",
                new { Id = command.UserId },
                transaction,
                cancellationToken: ct));
        }

        await IdentityData.WriteAuditAsync(
            connection, transaction!, command.ActorUserId, IdentityData.ActionUpdate, "User",
            command.UserId.ToString(CultureInfo.InvariantCulture),
            $"تحديث بيانات المستخدم: {current.UserName}", ct);

        var updated = await IdentityData.LoadUserDetailAsync(connection, transaction, command.UserId, ct)
            ?? throw new InvalidOperationException("The updated user could not be reloaded.");

        return Result<UserDetailDto>.Success(updated);
    }

    private readonly IUnitOfWork _unitOfWork;

    public UpdateUserHandler(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Result<UserDetailDto> Failure(string code, string message, ErrorType type) =>
        Result<UserDetailDto>.Failure(new Error(code, message, type));
}
