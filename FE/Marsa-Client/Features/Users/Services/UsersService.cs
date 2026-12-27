using Marsa.Client.Core.Abstractions;
using Marsa.Client.Core.Models;
using Marsa.Client.Features.Users.Models;

namespace Marsa.Client.Features.Users.Services;

public sealed class UsersService(IApiClient api)
{
    public Task<ApiResult<IReadOnlyList<UserDto>>> GetUsersAsync(CancellationToken ct = default) =>
        api.GetAsync<IReadOnlyList<UserDto>>("/api/v1/identity/users", ct);

    public Task<ApiResult<IReadOnlyList<RoleDto>>> GetRolesAsync(CancellationToken ct = default) =>
        api.GetAsync<IReadOnlyList<RoleDto>>("/api/v1/identity/roles", ct);
}
