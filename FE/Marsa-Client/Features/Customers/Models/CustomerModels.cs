namespace Marsa.Client.Features.Customers.Models;

public sealed record CustomerDto(
    int Id, int PartyId, string FullName, string? Mobile, string? NationalId,
    string? Email, bool IsActive, DateTime CreatedAt);

public sealed record CustomerPageDto(IReadOnlyList<CustomerDto> Items, int Page, int PageSize, int Total);
