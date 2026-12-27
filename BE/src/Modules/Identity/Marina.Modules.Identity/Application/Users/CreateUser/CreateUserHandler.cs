using System.Globalization;
using System.Text.RegularExpressions;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.Modules.Identity.Security;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Users.CreateUser;

public sealed record CreateUserCommand(int ActorUserId, CreateUserRequest Request) : ICommand<UserDetailDto>;

internal sealed class CreateUserHandler(IUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<CreateUserCommand, UserDetailDto>
{
    private static readonly Regex UserNamePattern = new(
        @"^[A-Za-z0-9._-]{3,50}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public async Task<Result<UserDetailDto>> Handle(CreateUserCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var userName = request.UserName?.Trim() ?? string.Empty;
        var fullNameAr = request.FullNameAr?.Trim() ?? string.Empty;
        var mobile = NormalizeOptional(request.Mobile);
        var email = NormalizeOptional(request.Email);

        if (!UserNamePattern.IsMatch(userName))
        {
            return Failure("VALIDATION_ERROR", "اسم المستخدم لازم يكون من 3 إلى 50 حرفًا (حروف إنجليزية أو أرقام أو . _ -).", ErrorType.Validation);
        }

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

        var policyError = PasswordPolicy.Validate(request.Password);
        if (policyError is not null)
        {
            return Failure("WEAK_PASSWORD", policyError, ErrorType.Validation);
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction;

        var roleError = await IdentityData.EnsureRolesExistAsync(connection, transaction!, request.RoleIds, ct);
        if (roleError is not null)
        {
            return Result<UserDetailDto>.Failure(roleError);
        }

        var roleIds = request.RoleIds!.Distinct().ToList();
        var departmentIds = request.DepartmentIds?.Distinct().ToList() ?? [];

        var departmentError = await IdentityData.EnsureDepartmentsExistAsync(connection, transaction!, departmentIds, ct);
        if (departmentError is not null)
        {
            return Result<UserDetailDto>.Failure(departmentError);
        }

        JobInfo? job;
        if (request.JobId is { } jobId)
        {
            job = await IdentityData.GetJobAsync(connection, transaction!, jobId, ct);
            if (job is null)
            {
                return Failure("JOB_NOT_FOUND", "الوظيفة المختارة غير موجودة.", ErrorType.Validation);
            }
        }
        else
        {
            job = await IdentityData.GetDefaultJobAsync(connection, transaction!, ct);
            if (job is null)
            {
                return Failure("JOB_NOT_FOUND", "لا توجد وظائف معرّفة في النظام.", ErrorType.Validation);
            }
        }

        var userNameTaken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM sec.Users WHERE UserName = @UserName",
            new { UserName = userName },
            transaction,
            cancellationToken: ct));
        if (userNameTaken > 0)
        {
            return Failure("USERNAME_TAKEN", $"اسم المستخدم '{userName}' مستخدم بالفعل.", ErrorType.Conflict);
        }

        var now = clock.UtcNow;

        var partyId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO core.Parties (PartyKind, FullNameAr, Mobile, Email, IsActive, CreatedAt, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES (1, @FullNameAr, @Mobile, @Email, 1, @Now, @CreatedBy)
            """,
            new { FullNameAr = fullNameAr, Mobile = mobile, Email = email, Now = now, CreatedBy = command.ActorUserId },
            transaction,
            cancellationToken: ct));

        var employeeId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO hr.Employees (PartyId, JobId, DepartmentId, HireDate)
            OUTPUT INSERTED.Id
            VALUES (@PartyId, @JobId, @DepartmentId, @HireDate)
            """,
            new
            {
                PartyId = partyId,
                JobId = job.Id,
                DepartmentId = departmentIds.Count > 0 ? departmentIds[0] : (int?)null,
                HireDate = now.Date
            },
            transaction,
            cancellationToken: ct));

        var userId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO sec.Users (EmployeeId, UserName, PasswordHash, IsActive, MustChangePassword)
            OUTPUT INSERTED.Id
            VALUES (@EmployeeId, @UserName, @PasswordHash, 1, 1)
            """,
            new
            {
                EmployeeId = employeeId,
                UserName = userName,
                PasswordHash = PasswordHasher.Hash(request.Password)
            },
            transaction,
            cancellationToken: ct));

        foreach (var roleId in roleIds)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO sec.UserRoles (UserId, RoleId) VALUES (@UserId, @RoleId)",
                new { UserId = userId, RoleId = roleId },
                transaction,
                cancellationToken: ct));
        }

        foreach (var departmentId in departmentIds)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO sec.UserDepartments (UserId, DepartmentId) VALUES (@UserId, @DepartmentId)",
                new { UserId = userId, DepartmentId = departmentId },
                transaction,
                cancellationToken: ct));
        }

        await IdentityData.WriteAuditAsync(
            connection, transaction!, command.ActorUserId, IdentityData.ActionCreate, "User",
            userId.ToString(CultureInfo.InvariantCulture),
            $"إنشاء مستخدم جديد: {userName} ({fullNameAr})", ct);

        var detail = await IdentityData.LoadUserDetailAsync(connection, transaction, userId, ct)
            ?? throw new InvalidOperationException("The created user could not be reloaded.");

        return Result<UserDetailDto>.Success(detail);
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Result<UserDetailDto> Failure(string code, string message, ErrorType type) =>
        Result<UserDetailDto>.Failure(new Error(code, message, type));
}
