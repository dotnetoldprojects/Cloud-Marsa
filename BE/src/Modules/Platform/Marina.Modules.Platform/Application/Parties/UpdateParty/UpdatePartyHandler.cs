using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.Parties.UpdateParty;

public sealed record UpdatePartyCommand(int ActorUserId, int PartyId, UpdatePartyRequest Request) : ICommand<PartyDto>;

internal sealed class UpdatePartyHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IClock clock)
    : ICommandHandler<UpdatePartyCommand, PartyDto>
{
    public async Task<Result<PartyDto>> Handle(UpdatePartyCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

        var current = await PlatformData.LoadPartyAsync(connection, transaction, command.PartyId, ct);
        if (current is null)
        {
            return Result<PartyDto>.Failure(new Error("PARTY_NOT_FOUND", "الشخص غير موجود.", ErrorType.NotFound));
        }

        var validation = await PlatformData.ValidatePartyAsync(
            connection,
            transaction,
            new PartyInput(
                request.PartyKind,
                request.FullNameAr,
                request.FullNameEn,
                request.NationalIdType,
                request.NationalId,
                request.NationalIdExpiry,
                request.BirthDate,
                request.Mobile,
                request.Email,
                request.Address,
                request.TaxNumber,
                request.IsActive),
            excludeId: command.PartyId,
            clock.UtcNow,
            ct);

        if (validation.IsFailure)
        {
            return Result<PartyDto>.Failure(validation.Error);
        }

        var values = validation.Value;

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE core.Parties
            SET PartyKind = @PartyKind,
                FullNameAr = @FullNameAr,
                FullNameEn = @FullNameEn,
                NationalIdType = @NationalIdType,
                NationalId = @NationalId,
                NationalIdExpiry = @NationalIdExpiry,
                BirthDate = @BirthDate,
                Mobile = @Mobile,
                Email = @Email,
                Address = @Address,
                TaxNumber = @TaxNumber,
                IsActive = @IsActive
            WHERE Id = @Id
            """,
            new
            {
                Id = command.PartyId,
                values.PartyKind,
                values.FullNameAr,
                values.FullNameEn,
                values.NationalIdType,
                values.NationalId,
                values.NationalIdExpiry,
                values.BirthDate,
                values.Mobile,
                values.Email,
                values.Address,
                values.TaxNumber,
                values.IsActive
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Update,
            "Party",
            command.PartyId.ToString(CultureInfo.InvariantCulture),
            $"تعديل شخص: {values.FullNameAr}",
            ct);

        var updated = await PlatformData.LoadPartyAsync(connection, transaction, command.PartyId, ct)
            ?? throw new InvalidOperationException("The updated party could not be reloaded.");

        return Result<PartyDto>.Success(updated);
    }
}
