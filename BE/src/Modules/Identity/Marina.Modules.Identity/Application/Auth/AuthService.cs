using System.Data.Common;
using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.Modules.Identity.Security;
using Marina.SharedKernel;
using Microsoft.Extensions.Options;

namespace Marina.Modules.Identity.Application.Auth;

internal sealed class UserAuthRow
{
    public int Id { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public bool MustChangePassword { get; set; }

    public int FailedLoginCount { get; set; }

    public DateTime? LockoutUntil { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public int TokenVersion { get; set; }

    public int EmployeeId { get; set; }

    public string FullNameAr { get; set; } = string.Empty;
}

internal sealed record UserAuthSnapshot(
    UserAuthRow User,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<DepartmentRefDto> Departments);

internal sealed class RefreshTokenRow
{
    public long Id { get; set; }

    public int UserId { get; set; }

    public Guid FamilyId { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    public string? RevokeReason { get; set; }

    public long? ReplacedByTokenId { get; set; }
}

internal sealed class AuthService(
    IDbConnectionFactory connectionFactory,
    JwtTokenService tokenService,
    IOptions<JwtOptions> jwtOptions,
    IClock clock) : IAuthService
{
    private const byte ActionUpdate = 2;
    private const byte ActionLogin = 6;
    private const byte ActionOther = 7;

    private static readonly Error InvalidCredentials = new(
        "INVALID_CREDENTIALS",
        "اسم المستخدم أو كلمة المرور غير صحيحين.",
        ErrorType.Unauthorized);

    private static readonly Error InvalidRefreshToken = new(
        "INVALID_REFRESH_TOKEN",
        "رمز التحديث غير صالح أو تم إلغاؤه. سجّل الدخول من جديد.",
        ErrorType.Unauthorized);

    private static readonly Error AccountInactive = new(
        "ACCOUNT_INACTIVE",
        "هذا الحساب غير مُفعّل. تواصل مع مسؤول النظام.",
        ErrorType.Forbidden);

    private static readonly Error Unauthenticated = new(
        "UNAUTHENTICATED",
        "المستخدم غير موجود أو غير مُصادق عليه.",
        ErrorType.Unauthorized);

    private const string UserColumns = """
        u.Id, u.UserName, u.PasswordHash, u.IsActive, u.MustChangePassword,
        u.FailedLoginCount, u.LockoutUntil, u.LastLoginAt, u.TokenVersion,
        u.EmployeeId, p.FullNameAr
        """;

    private static readonly string UserByUserNameSql = $"""
        SELECT {UserColumns}
        FROM sec.Users u
        INNER JOIN hr.Employees e ON e.Id = u.EmployeeId
        INNER JOIN core.Parties p ON p.Id = e.PartyId
        WHERE u.UserName = @UserName
        """;

    private static readonly string UserByIdSql = $"""
        SELECT {UserColumns}
        FROM sec.Users u
        INNER JOIN hr.Employees e ON e.Id = u.EmployeeId
        INNER JOIN core.Parties p ON p.Id = e.PartyId
        WHERE u.Id = @Id
        """;

    private readonly JwtOptions _jwt = jwtOptions.Value;

    public async Task<Result<LoginResponse>> LoginAsync(
        LoginRequest request,
        string? ipAddress,
        CancellationToken ct)
    {
        var userName = request.UserName?.Trim();
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(request.Password))
        {
            return Result<LoginResponse>.Failure(new Error(
                "VALIDATION_ERROR",
                "اسم المستخدم وكلمة المرور مطلوبان.",
                ErrorType.Validation));
        }

        var now = clock.UtcNow;
        var ip = NormalizeIp(ipAddress);

        await using var connection = await connectionFactory.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        var user = await connection.QuerySingleOrDefaultAsync<UserAuthRow>(
            new CommandDefinition(UserByUserNameSql, new { UserName = userName }, transaction, cancellationToken: ct));

        if (user is null)
        {
            await WriteAuditAsync(
                connection, transaction, null, ActionLogin, "User", "0",
                $"محاولة دخول فاشلة: المستخدم '{userName}' غير موجود", ip, now, ct);
            await transaction.CommitAsync(ct);
            return Result<LoginResponse>.Failure(InvalidCredentials);
        }

        if (!user.IsActive)
        {
            await WriteAuditAsync(
                connection, transaction, user.Id, ActionLogin, "User", user.Id.ToString(CultureInfo.InvariantCulture),
                "محاولة دخول لحساب غير مُفعّل", ip, now, ct);
            await transaction.CommitAsync(ct);
            return Result<LoginResponse>.Failure(AccountInactive);
        }

        if (user.LockoutUntil is { } lockoutUntil && lockoutUntil > now)
        {
            await WriteAuditAsync(
                connection, transaction, user.Id, ActionLogin, "User", user.Id.ToString(CultureInfo.InvariantCulture),
                "محاولة دخول لحساب مقفل مؤقتًا", ip, now, ct);
            await transaction.CommitAsync(ct);
            return Result<LoginResponse>.Failure(AccountLockedError());
        }

        if (!PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            var attempts = user.FailedLoginCount + 1;
            var lockedNow = attempts >= _jwt.MaxFailedAttempts;
            var newLockoutUntil = lockedNow ? now.AddMinutes(_jwt.LockoutMinutes) : (DateTime?)null;

            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE sec.Users
                SET FailedLoginCount = @FailedLoginCount,
                    LockoutUntil = @LockoutUntil
                WHERE Id = @Id
                """,
                new
                {
                    FailedLoginCount = lockedNow ? 0 : attempts,
                    LockoutUntil = newLockoutUntil,
                    user.Id
                },
                transaction,
                cancellationToken: ct));

            await WriteAuditAsync(
                connection, transaction, user.Id, ActionLogin, "User", user.Id.ToString(CultureInfo.InvariantCulture),
                lockedNow
                    ? $"محاولة دخول فاشلة — تم قفل الحساب لمدة {_jwt.LockoutMinutes} دقيقة"
                    : $"محاولة دخول فاشلة: كلمة مرور غير صحيحة (المحاولة {attempts})",
                ip, now, ct);

            await transaction.CommitAsync(ct);

            return Result<LoginResponse>.Failure(lockedNow ? AccountLockedError() : InvalidCredentials);
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sec.Users
            SET FailedLoginCount = 0,
                LockoutUntil = NULL,
                LastLoginAt = @Now
            WHERE Id = @Id
            """,
            new { Now = now, user.Id },
            transaction,
            cancellationToken: ct));

        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        user.LastLoginAt = now;

        var snapshot = await LoadSnapshotAsync(connection, transaction, user, ct);
        var tokens = await IssueRefreshAsync(connection, transaction, snapshot, Guid.NewGuid(), ip, now, ct);
        var accessToken = CreateAccessToken(snapshot);

        await WriteAuditAsync(
            connection, transaction, user.Id, ActionLogin, "User", user.Id.ToString(CultureInfo.InvariantCulture),
            "تسجيل دخول ناجح", ip, now, ct);

        await transaction.CommitAsync(ct);

        return Result<LoginResponse>.Success(new LoginResponse(
            new AuthTokensDto(accessToken.Token, tokens.RefreshToken, accessToken.ExpiresAtUtc, tokens.RefreshExpiresAtUtc),
            ToUserDto(snapshot)));
    }

    public async Task<Result<LoginResponse>> RefreshAsync(
        RefreshRequest request,
        string? ipAddress,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return Result<LoginResponse>.Failure(InvalidRefreshToken);
        }

        var now = clock.UtcNow;
        var ip = NormalizeIp(ipAddress);
        var tokenHash = RefreshTokenGenerator.Hash(request.RefreshToken.Trim());

        await using var connection = await connectionFactory.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        var existing = await connection.QuerySingleOrDefaultAsync<RefreshTokenRow>(new CommandDefinition(
            """
            SELECT Id, UserId, FamilyId, ExpiresAt, RevokedAt, RevokeReason, ReplacedByTokenId
            FROM sec.RefreshTokens WITH (UPDLOCK, ROWLOCK)
            WHERE TokenHash = @TokenHash
            """,
            new { TokenHash = tokenHash },
            transaction,
            cancellationToken: ct));

        if (existing is null)
        {
            await transaction.RollbackAsync(ct);
            return Result<LoginResponse>.Failure(InvalidRefreshToken);
        }

        if (existing.RevokedAt is not null)
        {
            var wasRotated = existing.ReplacedByTokenId is not null ||
                             string.Equals(existing.RevokeReason, "Rotated", StringComparison.Ordinal);

            if (wasRotated)
            {
                // A rotated token was replayed: assume theft and revoke the whole token family.
                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE sec.RefreshTokens
                    SET RevokedAt = @Now, RevokedByIp = @Ip, RevokeReason = 'ReuseDetected'
                    WHERE FamilyId = @FamilyId AND RevokedAt IS NULL
                    """,
                    new { Now = now, Ip = ip, existing.FamilyId },
                    transaction,
                    cancellationToken: ct));

                await WriteAuditAsync(
                    connection, transaction, existing.UserId, ActionOther, "RefreshToken",
                    existing.Id.ToString(CultureInfo.InvariantCulture),
                    "اكتشاف إعادة استخدام رمز تحديث — تم إلغاء كل رموز العائلة", ip, now, ct);

                await transaction.CommitAsync(ct);
            }
            else
            {
                await transaction.RollbackAsync(ct);
            }

            return Result<LoginResponse>.Failure(InvalidRefreshToken);
        }

        if (existing.ExpiresAt <= now)
        {
            await transaction.RollbackAsync(ct);
            return Result<LoginResponse>.Failure(new Error(
                "REFRESH_TOKEN_EXPIRED",
                "انتهت صلاحية رمز التحديث. سجّل الدخول من جديد.",
                ErrorType.Unauthorized));
        }

        var user = await LoadUserByIdAsync(connection, transaction, existing.UserId, ct);
        if (user is null || !user.IsActive)
        {
            await transaction.RollbackAsync(ct);
            return Result<LoginResponse>.Failure(Unauthenticated);
        }

        var snapshot = await LoadSnapshotAsync(connection, transaction, user, ct);
        var newTokens = await IssueRefreshAsync(connection, transaction, snapshot, existing.FamilyId, ip, now, ct);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sec.RefreshTokens
            SET RevokedAt = @Now,
                RevokedByIp = @Ip,
                RevokeReason = 'Rotated',
                ReplacedByTokenId = @NewTokenId
            WHERE Id = @OldTokenId
            """,
            new { Now = now, Ip = ip, NewTokenId = newTokens.Id, OldTokenId = existing.Id },
            transaction,
            cancellationToken: ct));

        var accessToken = CreateAccessToken(snapshot);

        await WriteAuditAsync(
            connection, transaction, user.Id, ActionOther, "RefreshToken",
            newTokens.Id.ToString(CultureInfo.InvariantCulture), "تجديد الجلسة", ip, now, ct);

        await transaction.CommitAsync(ct);

        return Result<LoginResponse>.Success(new LoginResponse(
            new AuthTokensDto(accessToken.Token, newTokens.RefreshToken, accessToken.ExpiresAtUtc, newTokens.RefreshExpiresAtUtc),
            ToUserDto(snapshot)));
    }

    public async Task<Result<AuthUserDto>> GetProfileAsync(int userId, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var user = await LoadUserByIdAsync(connection, null, userId, ct);
        if (user is null || !user.IsActive)
        {
            return Result<AuthUserDto>.Failure(Unauthenticated);
        }

        var snapshot = await LoadSnapshotAsync(connection, null, user, ct);
        return Result<AuthUserDto>.Success(ToUserDto(snapshot));
    }

    public async Task<Result<AuthTokensDto>> ChangePasswordAsync(
        int userId,
        ChangePasswordRequest request,
        string? ipAddress,
        CancellationToken ct)
    {
        var now = clock.UtcNow;
        var ip = NormalizeIp(ipAddress);

        await using var connection = await connectionFactory.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        var user = await LoadUserByIdAsync(connection, transaction, userId, ct);
        if (user is null || !user.IsActive)
        {
            await transaction.RollbackAsync(ct);
            return Result<AuthTokensDto>.Failure(Unauthenticated);
        }

        if (!PasswordHasher.Verify(request.CurrentPassword ?? string.Empty, user.PasswordHash))
        {
            await WriteAuditAsync(
                connection, transaction, user.Id, ActionUpdate, "User", user.Id.ToString(CultureInfo.InvariantCulture),
                "فشل تغيير كلمة المرور: كلمة المرور الحالية غير صحيحة", ip, now, ct);
            await transaction.CommitAsync(ct);
            return Result<AuthTokensDto>.Failure(new Error(
                "INVALID_CURRENT_PASSWORD",
                "كلمة المرور الحالية غير صحيحة.",
                ErrorType.Validation));
        }

        var policyError = PasswordPolicy.Validate(request.NewPassword);
        if (policyError is not null)
        {
            await transaction.RollbackAsync(ct);
            return Result<AuthTokensDto>.Failure(new Error("WEAK_PASSWORD", policyError, ErrorType.Validation));
        }

        if (PasswordHasher.Verify(request.NewPassword, user.PasswordHash))
        {
            await transaction.RollbackAsync(ct);
            return Result<AuthTokensDto>.Failure(new Error(
                "SAME_PASSWORD",
                "كلمة المرور الجديدة لازم تختلف عن كلمة المرور الحالية.",
                ErrorType.Validation));
        }

        var newHash = PasswordHasher.Hash(request.NewPassword);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sec.Users
            SET PasswordHash = @PasswordHash,
                MustChangePassword = 0,
                TokenVersion = TokenVersion + 1,
                FailedLoginCount = 0,
                LockoutUntil = NULL
            WHERE Id = @Id
            """,
            new { PasswordHash = newHash, user.Id },
            transaction,
            cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sec.RefreshTokens
            SET RevokedAt = @Now, RevokedByIp = @Ip, RevokeReason = 'PasswordChanged'
            WHERE UserId = @UserId AND RevokedAt IS NULL
            """,
            new { Now = now, Ip = ip, UserId = user.Id },
            transaction,
            cancellationToken: ct));

        user.PasswordHash = newHash;
        user.MustChangePassword = false;
        user.TokenVersion += 1;

        var snapshot = await LoadSnapshotAsync(connection, transaction, user, ct);
        var tokens = await IssueRefreshAsync(connection, transaction, snapshot, Guid.NewGuid(), ip, now, ct);
        var accessToken = CreateAccessToken(snapshot);

        await WriteAuditAsync(
            connection, transaction, user.Id, ActionUpdate, "User", user.Id.ToString(CultureInfo.InvariantCulture),
            "تم تغيير كلمة المرور", ip, now, ct);

        await transaction.CommitAsync(ct);

        return Result<AuthTokensDto>.Success(new AuthTokensDto(
            accessToken.Token, tokens.RefreshToken, accessToken.ExpiresAtUtc, tokens.RefreshExpiresAtUtc));
    }

    public async Task<Result<bool>> LogoutAsync(
        int userId,
        LogoutRequest request,
        string? ipAddress,
        CancellationToken ct)
    {
        var now = clock.UtcNow;
        var ip = NormalizeIp(ipAddress);

        await using var connection = await connectionFactory.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        var allDevices = request.AllDevices || string.IsNullOrWhiteSpace(request.RefreshToken);

        if (allDevices)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE sec.RefreshTokens
                SET RevokedAt = @Now, RevokedByIp = @Ip, RevokeReason = @Reason
                WHERE UserId = @UserId AND RevokedAt IS NULL
                """,
                new { Now = now, Ip = ip, Reason = request.AllDevices ? "LogoutAll" : "Logout", UserId = userId },
                transaction,
                cancellationToken: ct));

            if (request.AllDevices)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE sec.Users SET TokenVersion = TokenVersion + 1 WHERE Id = @UserId",
                    new { UserId = userId },
                    transaction,
                    cancellationToken: ct));
            }
        }
        else
        {
            var tokenHash = RefreshTokenGenerator.Hash(request.RefreshToken!.Trim());
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE sec.RefreshTokens
                SET RevokedAt = @Now, RevokedByIp = @Ip, RevokeReason = 'Logout'
                WHERE UserId = @UserId AND TokenHash = @TokenHash AND RevokedAt IS NULL
                """,
                new { Now = now, Ip = ip, UserId = userId, TokenHash = tokenHash },
                transaction,
                cancellationToken: ct));
        }

        await WriteAuditAsync(
            connection, transaction, userId, ActionOther, "User", userId.ToString(CultureInfo.InvariantCulture),
            request.AllDevices ? "تسجيل خروج من كل الأجهزة" : "تسجيل خروج", ip, now, ct);

        await transaction.CommitAsync(ct);
        return Result<bool>.Success(true);
    }

    private IssuedAccessToken CreateAccessToken(UserAuthSnapshot snapshot) =>
        tokenService.CreateAccessToken(new AccessTokenSubject(
            snapshot.User.Id,
            snapshot.User.UserName,
            snapshot.User.FullNameAr,
            snapshot.Roles,
            snapshot.Permissions,
            snapshot.User.MustChangePassword,
            snapshot.User.TokenVersion));

    private Error AccountLockedError() => new(
        "ACCOUNT_LOCKED",
        $"تم قفل الحساب مؤقتًا لمدة {_jwt.LockoutMinutes} دقيقة بسبب تكرار المحاولات الخاطئة.",
        ErrorType.Forbidden);

    private static async Task<UserAuthRow?> LoadUserByIdAsync(
        DbConnection connection,
        DbTransaction? transaction,
        int userId,
        CancellationToken ct)
    {
        return await connection.QuerySingleOrDefaultAsync<UserAuthRow>(
            new CommandDefinition(UserByIdSql, new { Id = userId }, transaction, cancellationToken: ct));
    }

    private async Task<UserAuthSnapshot> LoadSnapshotAsync(
        DbConnection connection,
        DbTransaction? transaction,
        UserAuthRow user,
        CancellationToken ct)
    {
        var parameters = new { user.Id };

        var roles = (await connection.QueryAsync<string>(new CommandDefinition(
            """
            SELECT r.Name
            FROM sec.Roles r
            INNER JOIN sec.UserRoles ur ON ur.RoleId = r.Id
            WHERE ur.UserId = @Id
            ORDER BY r.Name
            """,
            parameters, transaction, cancellationToken: ct))).AsList();

        var permissions = (await connection.QueryAsync<string>(new CommandDefinition(
            """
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
            """,
            parameters, transaction, cancellationToken: ct))).AsList();

        var departments = (await connection.QueryAsync<DepartmentRefDto>(new CommandDefinition(
            """
            SELECT d.Id, d.Code, d.NameAr
            FROM sec.UserDepartments ud
            INNER JOIN core.Departments d ON d.Id = ud.DepartmentId
            WHERE ud.UserId = @Id
            ORDER BY d.Id
            """,
            parameters, transaction, cancellationToken: ct))).AsList();

        return new UserAuthSnapshot(user, roles, permissions, departments);
    }

    private async Task<IssuedRefreshToken> IssueRefreshAsync(
        DbConnection connection,
        DbTransaction transaction,
        UserAuthSnapshot snapshot,
        Guid familyId,
        string? ip,
        DateTime now,
        CancellationToken ct)
    {
        var rawToken = RefreshTokenGenerator.Generate();
        var tokenHash = RefreshTokenGenerator.Hash(rawToken);
        var expiresAt = now.AddDays(_jwt.RefreshTokenDays);

        var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            """
            INSERT INTO sec.RefreshTokens (UserId, TokenHash, FamilyId, ExpiresAt, CreatedAt, CreatedByIp)
            OUTPUT INSERTED.Id
            VALUES (@UserId, @TokenHash, @FamilyId, @ExpiresAt, @CreatedAt, @CreatedByIp)
            """,
            new
            {
                UserId = snapshot.User.Id,
                TokenHash = tokenHash,
                FamilyId = familyId,
                ExpiresAt = expiresAt,
                CreatedAt = now,
                CreatedByIp = ip
            },
            transaction,
            cancellationToken: ct));

        return new IssuedRefreshToken(id, rawToken, expiresAt);
    }

    private static AuthUserDto ToUserDto(UserAuthSnapshot snapshot) => new(
        snapshot.User.Id,
        snapshot.User.UserName,
        snapshot.User.FullNameAr,
        snapshot.User.MustChangePassword,
        snapshot.Roles,
        snapshot.Permissions,
        snapshot.Departments);

    private static async Task WriteAuditAsync(
        DbConnection connection,
        DbTransaction transaction,
        int? userId,
        byte action,
        string entityName,
        string entityId,
        string summary,
        string? ip,
        DateTime now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO sec.AuditLog (OccurredAt, UserId, Action, EntityName, EntityId, Summary, IpAddress)
            VALUES (@OccurredAt, @UserId, @Action, @EntityName, @EntityId, @Summary, @IpAddress)
            """,
            new
            {
                OccurredAt = now,
                UserId = userId,
                Action = action,
                EntityName = entityName,
                EntityId = entityId,
                Summary = summary,
                IpAddress = ip
            },
            transaction,
            cancellationToken: ct));
    }

    private static string? NormalizeIp(string? ipAddress)
    {
        if (string.IsNullOrWhiteSpace(ipAddress))
        {
            return null;
        }

        var trimmed = ipAddress.Trim();
        return trimmed.Length <= 45 ? trimmed : trimmed[..45];
    }

    private sealed record IssuedRefreshToken(long Id, string RefreshToken, DateTime RefreshExpiresAtUtc);
}
