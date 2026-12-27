using System.Globalization;
using Dapper;
using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.Parties.CreateParty;

public sealed record CreatePartyCommand(int ActorUserId, CreatePartyRequest Request) : ICommand<PartyDto>;

internal sealed class CreatePartyHandler(
    IUnitOfWork unitOfWork,
    IAuditLogWriter auditLog,
    IClock clock)
    : ICommandHandler<CreatePartyCommand, PartyDto>
{
    public async Task<Result<PartyDto>> Handle(CreatePartyCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction!;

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
                request.IsActive ?? true),
            excludeId: null,
            clock.UtcNow,
            ct);

        if (validation.IsFailure)
        {
            return Result<PartyDto>.Failure(validation.Error);
        }

        var values = validation.Value;

        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO core.Parties
                (PartyKind, FullNameAr, FullNameEn, NationalIdType, NationalId, NationalIdExpiry,
                 BirthDate, Mobile, Email, Address, TaxNumber, IsActive, CreatedAt, CreatedBy)
            OUTPUT INSERTED.Id
            VALUES
                (@PartyKind, @FullNameAr, @FullNameEn, @NationalIdType, @NationalId, @NationalIdExpiry,
                 @BirthDate, @Mobile, @Email, @Address, @TaxNumber, @IsActive, @CreatedAt, @CreatedBy)
            """,
            new
            {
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
                values.IsActive,
                CreatedAt = clock.UtcNow,
                CreatedBy = command.ActorUserId
            },
            transaction,
            cancellationToken: ct));

        await auditLog.WriteAsync(
            command.ActorUserId,
            AuditActions.Create,
            "Party",
            id.ToString(CultureInfo.InvariantCulture),
            $"إنشاء شخص: {values.FullNameAr}",
            ct);

        var created = await PlatformData.LoadPartyAsync(connection, transaction, id, ct)
            ?? throw new InvalidOperationException("The created party could not be reloaded.");

        return Result<PartyDto>.Success(created);
    }
}
