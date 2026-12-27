using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Security;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Users.ResetUserPassword;

public sealed record ResetUserPasswordCommand(int ActorUserId, int UserId, string NewPassword) : ICommand<bool>;

internal sealed class ResetUserPasswordHandler(IUnitOfWork unitOfWork)
    : ICommandHandler<ResetUserPasswordCommand, bool>
{
    public async Task<Result<bool>> Handle(ResetUserPasswordCommand command, CancellationToken ct)
    {
        var policyError = PasswordPolicy.Validate(command.NewPassword);
        if (policyError is not null)
        {
            return Result<bool>.Failure(new Error("WEAK_PASSWORD", policyError, ErrorType.Validation));
        }

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction;

        var userName = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT UserName FROM sec.Users WHERE Id = @Id",
            new { Id = command.UserId },
            transaction,
            cancellationToken: ct));

        if (userName is null)
        {
            return Result<bool>.Failure(new Error("USER_NOT_FOUND", "المستخدم غير موجود.", ErrorType.NotFound));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sec.Users
            SET PasswordHash = @PasswordHash,
                MustChangePassword = 1,
                TokenVersion = TokenVersion + 1,
                FailedLoginCount = 0,
                LockoutUntil = NULL
            WHERE Id = @Id
            """,
            new { Id = command.UserId, PasswordHash = PasswordHasher.Hash(command.NewPassword) },
            transaction,
            cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sec.RefreshTokens
            SET RevokedAt = SYSUTCDATETIME(), RevokeReason = 'AdminReset'
            WHERE UserId = @UserId AND RevokedAt IS NULL
            """,
            new { command.UserId },
            transaction,
            cancellationToken: ct));

        await IdentityData.WriteAuditAsync(
            connection, transaction!, command.ActorUserId, IdentityData.ActionUpdate, "User",
            command.UserId.ToString(CultureInfo.InvariantCulture),
            $"إعادة تعيين كلمة المرور للمستخدم: {userName}", ct);

        return Result<bool>.Success(true);
    }
}
