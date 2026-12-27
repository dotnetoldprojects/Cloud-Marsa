using Marina.Application.Abstractions;
using Marina.Modules.Platform.Contracts;

namespace Marina.Modules.Platform.Application.Departments.GetDepartments;

public sealed record GetDepartmentsQuery : IQuery<IReadOnlyList<DepartmentDto>>;
