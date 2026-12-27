using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Users.SetPermissionOverride;

public sealed record SetUserPermissionOverrideCommand(
    int ActorUserId,
    int UserId,
    string PermissionCode,
    bool IsGranted) : ICommand<UserDetailDto>;

internal sealed class SetUserPermissionOverrideHandler(IUnitOfWork unitOfWork)
    : ICommandHandler<SetUserPermissionOverrideCommand, UserDetailDto>
{
    public async Task<Result<UserDetailDto>> Handle(SetUserPermissionOverrideCommand command, CancellationToken ct)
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

        await connection.ExecuteAsync(new CommandDefinition(
            """
            IF EXISTS (
                SELECT 1 FROM sec.UserPermissionOverrides
                WHERE UserId = @UserId AND PermissionId = @PermissionId)
                UPDATE sec.UserPermissionOverrides
                SET IsGranted = @IsGranted
                WHERE UserId = @UserId AND PermissionId = @PermissionId
            ELSE
                INSERT INTO sec.UserPermissionOverrides (UserId, PermissionId, IsGranted)
                VALUES (@UserId, @PermissionId, @IsGranted)
            """,
            new { UserId = command.UserId, PermissionId = permissionId.Value, command.IsGranted },
            transaction,
            cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE sec.Users SET TokenVersion = TokenVersion + 1 WHERE Id = @Id",
            new { Id = command.UserId },
            transaction,
            cancellationToken: ct));

        await IdentityData.WriteAuditAsync(
            connection, transaction!, command.ActorUserId, IdentityData.ActionUpdate, "User",
            command.UserId.ToString(CultureInfo.InvariantCulture),
            command.IsGranted
                ? $"منح صلاحية '{code}' استثنائيًا للمستخدم"
                : $"منع صلاحية '{code}' استثنائيًا للمستخدم",
            ct);

        var detail = await IdentityData.LoadUserDetailAsync(connection, transaction, command.UserId, ct)
            ?? throw new InvalidOperationException("The updated user could not be reloaded.");

        return Result<UserDetailDto>.Success(detail);
    }

    private static Result<UserDetailDto> Failure(string code, string message, ErrorType type) =>
        Result<UserDetailDto>.Failure(new Error(code, message, type));
}
