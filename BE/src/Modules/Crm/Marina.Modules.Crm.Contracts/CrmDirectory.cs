namespace Marina.Modules.Crm.Contracts;

/// <summary>
/// Read-only access to Crm data for other modules (boundary-respecting alternative to cross-schema SQL).
/// </summary>
public interface ICrmDirectory
{
    Task<CustomerDto?> FindCustomerAsync(int customerId, CancellationToken ct = default);
}
