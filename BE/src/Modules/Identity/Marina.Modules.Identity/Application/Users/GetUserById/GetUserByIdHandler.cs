using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;
using Marina.SharedKernel;

namespace Marina.Modules.Identity.Application.Users.GetUserById;

public sealed record GetUserByIdQuery(int UserId) : IQuery<UserDetailDto>;

internal sealed class GetUserByIdHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetUserByIdQuery, UserDetailDto>
{
    public async Task<Result<UserDetailDto>> Handle(GetUserByIdQuery query, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenAsync(ct);
        var detail = await IdentityData.LoadUserDetailAsync(connection, null, query.UserId, ct);

        return detail is null
            ? Result<UserDetailDto>.Failure(new Error("USER_NOT_FOUND", "المستخدم غير موجود.", ErrorType.NotFound))
            : Result<UserDetailDto>.Success(detail);
    }
}
