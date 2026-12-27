using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Users.RemovePermissionOverride;

public sealed record RemoveUserPermissionOverrideCommand(
    int ActorUserId,
    int UserId,
    string PermissionCode) : ICommand<bool>;

internal sealed class RemoveUserPermissionOverrideHandler(IUnitOfWork unitOfWork)
    : ICommandHandler<RemoveUserPermissionOverrideCommand, bool>
{
    public async Task<Result<bool>> Handle(RemoveUserPermissionOverrideCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction;

        var userExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM sec.Users WHERE Id = @Id",
            new { Id = command.UserId },
            transaction,
            cancellationToken: ct));
        if (userExists == 0)
        {
            return Failure("USER_NOT_FOUND", "المستخدم غير موجود.", ErrorType.NotFound);
        }

        if (command.UserId == command.ActorUserId)
        {
            return Failure(
                "CANNOT_MODIFY_SELF_PERMISSIONS",
                "لا يمكنك تعديل صلاحياتك الاستثنائية بنفسك.",
                ErrorType.Validation);
        }

        var code = command.PermissionCode?.Trim() ?? string.Empty;
        var permissionId = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
            "SELECT Id FROM sec.Permissions WHERE Code = @Code",
            new { Code = code },
            transaction,
            cancellationToken: ct));
        if (permissionId is null)
        {
            return Failure("PERMISSION_NOT_FOUND", $"الصلاحية '{code}' غير موجودة.", ErrorType.NotFound);
        }

        var deleted = await connection.ExecuteAsync(new CommandDefinition(
            """
            DELETE FROM sec.UserPermissionOverrides
            WHERE UserId = @UserId AND PermissionId = @PermissionId
            """,
            new { UserId = command.UserId, PermissionId = permissionId.Value },
            transaction,
            cancellationToken: ct));
        if (deleted == 0)
        {
            return Failure("OVERRIDE_NOT_FOUND", "لا يوجد استثناء صلاحية بهذا الاسم لهذا المستخدم.", ErrorType.NotFound);
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE sec.Users SET TokenVersion = TokenVersion + 1 WHERE Id = @Id",
            new { Id = command.UserId },
            transaction,
            cancellationToken: ct));

        await IdentityData.WriteAuditAsync(
            connection, transaction!, command.ActorUserId, IdentityData.ActionDelete, "User",
            command.UserId.ToString(CultureInfo.InvariantCulture),
            $"إزالة الاستثناء على صلاحية '{code}' للمستخدم",
            ct);

        return Result<bool>.Success(true);
    }

    private static Result<bool> Failure(string code, string message, ErrorType type) =>
        Result<bool>.Failure(new Error(code, message, type));
}
