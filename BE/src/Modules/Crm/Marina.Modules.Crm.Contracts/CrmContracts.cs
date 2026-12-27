namespace Marina.Modules.Crm.Contracts;

public static class CrmContracts
{
    public const string ModuleName = "Crm";
}

public sealed record CustomerDto(
    int Id,
    int PartyId,
    string FullNameAr,
    string? Mobile,
    string? Email,
    string? NationalId,
    bool PartyIsActive,
    string? Notes);

public sealed record CustomerPageDto(
    IReadOnlyList<CustomerDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CreateCustomerRequest(int PartyId, string? Notes);

public sealed record UpdateCustomerRequest(string? Notes);
