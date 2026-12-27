using Marina.Application.Abstractions;
using Marina.Modules.Identity.Contracts;

namespace Marina.Modules.Identity.Application.Users.GetUsers;

public sealed record GetUsersQuery : IQuery<IReadOnlyList<UserListItemDto>>;
