using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Roles.DeleteRole;

public sealed record DeleteRoleCommand(int ActorUserId, int RoleId) : ICommand<bool>;

internal sealed class DeleteRoleHandler(IUnitOfWork unitOfWork) : ICommandHandler<DeleteRoleCommand, bool>
{
    public async Task<Result<bool>> Handle(DeleteRoleCommand command, CancellationToken ct)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction;

        var role = await connection.QuerySingleOrDefaultAsync<RoleRow>(new CommandDefinition(
            """
            SELECT r.Id, r.Name, r.IsSystem,
                   (SELECT COUNT(*) FROM sec.UserRoles ur WHERE ur.RoleId = r.Id) AS UserCount
            FROM sec.Roles r
            WHERE r.Id = @Id
            """,
            new { Id = command.RoleId },
            transaction,
            cancellationToken: ct));

        if (role is null)
        {
            return Result<bool>.Failure(new Error("ROLE_NOT_FOUND", "الدور غير موجود.", ErrorType.NotFound));
        }

        if (role.IsSystem)
        {
            return Result<bool>.Failure(new Error(
                "ROLE_SYSTEM_IMMUTABLE",
                "لا يمكن حذف أدوار النظام.",
                ErrorType.Forbidden));
        }

        if (role.UserCount > 0)
        {
            return Result<bool>.Failure(new Error(
                "ROLE_IN_USE",
                "لا يمكن حذف دور مرتبط بمستخدمين. أزل الدور عن المستخدمين أولًا.",
                ErrorType.Conflict));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM sec.RolePermissions WHERE RoleId = @RoleId",
            new { RoleId = command.RoleId },
            transaction,
            cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM sec.Roles WHERE Id = @Id",
            new { Id = command.RoleId },
            transaction,
            cancellationToken: ct));

        await IdentityData.WriteAuditAsync(
            connection, transaction!, command.ActorUserId, IdentityData.ActionDelete, "Role",
            command.RoleId.ToString(CultureInfo.InvariantCulture),
            $"حذف الدور: {role.Name}", ct);

        return Result<bool>.Success(true);
    }

    private sealed class RoleRow
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public bool IsSystem { get; set; }

        public int UserCount { get; set; }
    }
}
