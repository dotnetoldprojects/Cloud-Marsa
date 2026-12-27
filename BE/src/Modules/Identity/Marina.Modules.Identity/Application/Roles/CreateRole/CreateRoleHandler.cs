using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Roles.CreateRole;

public sealed record CreateRoleCommand(int ActorUserId, CreateRoleRequest Request) : ICommand<RoleDto>;

internal sealed class CreateRoleHandler(IUnitOfWork unitOfWork)
    : ICommandHandler<CreateRoleCommand, RoleDto>
{
    public async Task<Result<RoleDto>> Handle(CreateRoleCommand command, CancellationToken ct)
    {
        var name = command.Request.Name?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 60)
        {
            return Failure("VALIDATION_ERROR", "اسم الدور مطلوب (من حرفين إلى 60 حرفًا).", ErrorType.Validation);
        }

        var codes = command.Request.PermissionCodes?
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList() ?? [];

        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction;

        var permissionError = await IdentityData.EnsurePermissionCodesExistAsync(connection, transaction!, codes, ct);
        if (permissionError is not null)
        {
            return Result<RoleDto>.Failure(permissionError);
        }

        var nameTaken = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM sec.Roles WHERE Name = @Name",
            new { Name = name },
            transaction,
            cancellationToken: ct));
        if (nameTaken > 0)
        {
            return Failure("ROLE_NAME_TAKEN", $"اسم الدور '{name}' مستخدم بالفعل.", ErrorType.Conflict);
        }

        var roleId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO sec.Roles (Name, IsSystem)
            OUTPUT INSERTED.Id
            VALUES (@Name, 0)
            """,
            new { Name = name },
            transaction,
            cancellationToken: ct));

        foreach (var code in codes)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO sec.RolePermissions (RoleId, PermissionId)
                SELECT @RoleId, Id FROM sec.Permissions WHERE Code = @Code
                """,
                new { RoleId = roleId, Code = code },
                transaction,
                cancellationToken: ct));
        }

        await IdentityData.WriteAuditAsync(
            connection, transaction!, command.ActorUserId, IdentityData.ActionCreate, "Role",
            roleId.ToString(CultureInfo.InvariantCulture),
            $"إنشاء دور جديد: {name} ({codes.Count} صلاحية)", ct);

        var role = await IdentityData.LoadRoleAsync(connection, transaction, roleId, ct)
            ?? throw new InvalidOperationException("The created role could not be reloaded.");

        return Result<RoleDto>.Success(role);
    }

    private static Result<RoleDto> Failure(string code, string message, ErrorType type) =>
        Result<RoleDto>.Failure(new Error(code, message, type));
}
