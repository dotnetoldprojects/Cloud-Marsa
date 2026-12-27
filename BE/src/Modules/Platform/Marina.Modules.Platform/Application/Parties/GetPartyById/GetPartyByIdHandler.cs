using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Platform.Application.Parties.GetPartyById;

public sealed record GetPartyByIdQuery(int Id) : IQuery<PartyDto>;

internal sealed class GetPartyByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetPartyByIdQuery, PartyDto>
{
    public async Task<Result<PartyDto>> Handle(GetPartyByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var party = await PlatformData.LoadPartyAsync(connection, null, query.Id, ct);

        return party is null
            ? Result<PartyDto>.Failure(new Error("PARTY_NOT_FOUND", "الشخص غير موجود.", ErrorType.NotFound))
            : Result<PartyDto>.Success(party);
    }
}
