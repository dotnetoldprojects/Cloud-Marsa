using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Roles.UpdateRole;

public sealed record UpdateRoleCommand(int ActorUserId, int RoleId, UpdateRoleRequest Request) : ICommand<RoleDto>;

internal sealed class UpdateRoleHandler(IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateRoleCommand, RoleDto>
{
    public async Task<Result<RoleDto>> Handle(UpdateRoleCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction;

        var current = await IdentityData.LoadRoleAsync(connection, transaction, command.RoleId, ct);
        if (current is null)
        {
            return Failure("ROLE_NOT_FOUND", "الدور غير موجود.", ErrorType.NotFound);
        }

        if (string.Equals(current.Name, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return Failure("ROLE_IMMUTABLE", "دور مدير النظام (Admin) لا يمكن تعديله.", ErrorType.Forbidden);
        }

        var newName = string.IsNullOrWhiteSpace(command.Request.Name) ? current.Name : command.Request.Name.Trim();
        if (newName.Length is < 2 or > 60)
        {
            return Failure("VALIDATION_ERROR", "اسم الدور لازم يكون من حرفين إلى 60 حرفًا.", ErrorType.Validation);
        }

        if (!string.Equals(newName, current.Name, StringComparison.Ordinal))
        {
            if (current.IsSystem)
            {
                return Failure("ROLE_SYSTEM_IMMUTABLE", "لا يمكن تغيير اسم أدوار النظام.", ErrorType.Forbidden);
            }

            var nameTaken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM sec.Roles WHERE Name = @Name AND Id <> @Id",
                new { Name = newName, Id = command.RoleId },
                transaction,
                cancellationToken: ct));
            if (nameTaken > 0)
            {
                return Failure("ROLE_NAME_TAKEN", $"اسم الدور '{newName}' مستخدم بالفعل.", ErrorType.Conflict);
            }
        }

        if (command.Request.PermissionCodes is null)
        {
            return Failure("VALIDATION_ERROR", "قائمة الصلاحيات مطلوبة (أرسل قائمة فارغة لإزالة كل الصلاحيات).", ErrorType.Validation);
        }

        var codes = command.Request.PermissionCodes
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var permissionError = await IdentityData.EnsurePermissionCodesExistAsync(connection, transaction!, codes, ct);
        if (permissionError is not null)
        {
            return Result<RoleDto>.Failure(permissionError);
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE sec.Roles SET Name = @Name WHERE Id = @Id",
            new { Name = newName, Id = command.RoleId },
            transaction,
            cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM sec.RolePermissions WHERE RoleId = @RoleId",
            new { RoleId = command.RoleId },
            transaction,
            cancellationToken: ct));

        foreach (var code in codes)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO sec.RolePermissions (RoleId, PermissionId)
                SELECT @RoleId, Id FROM sec.Permissions WHERE Code = @Code
                """,
                new { RoleId = command.RoleId, Code = code },
                transaction,
                cancellationToken: ct));
        }

        // Permissions of this role changed: invalidate the access tokens of its users so the
        // change takes effect immediately (their refresh tokens still work and issue new tokens).
        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sec.Users
            SET TokenVersion = TokenVersion + 1
            WHERE Id IN (SELECT UserId FROM sec.UserRoles WHERE RoleId = @RoleId)
            """,
            new { RoleId = command.RoleId },
            transaction,
            cancellationToken: ct));

        await IdentityData.WriteAuditAsync(
            connection, transaction!, command.ActorUserId, IdentityData.ActionUpdate, "Role",
            command.RoleId.ToString(CultureInfo.InvariantCulture),
            $"تحديث الدور {newName}: ({codes.Count} صلاحية)", ct);

        var updated = await IdentityData.LoadRoleAsync(connection, transaction, command.RoleId, ct)
            ?? throw new InvalidOperationException("The updated role could not be reloaded.");

        return Result<RoleDto>.Success(updated);
    }

    private static Result<RoleDto> Failure(string code, string message, ErrorType type) =>
        Result<RoleDto>.Failure(new Error(code, message, type));
}
