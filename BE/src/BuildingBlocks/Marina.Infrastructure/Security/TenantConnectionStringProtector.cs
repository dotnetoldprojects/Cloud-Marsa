using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Marina.Infrastructure.Security;

/// <summary>
/// Encrypts tenant connection strings stored in catalog.Tenants.ConnectionStringEncrypted.
/// The Data Protection key ring is persisted on disk and must be backed up with the catalog database.
/// </summary>
public sealed class TenantConnectionStringProtector
{
    private readonly IDataProtector _protector;

    public TenantConnectionStringProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("Marina.Catalog.TenantConnectionStrings.v1");
    }

    public string Protect(string plainConnectionString) => _protector.Protect(plainConnectionString);

    public string Unprotect(string protectedConnectionString)
    {
        try
        {
            return _protector.Unprotect(protectedConnectionString);
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException(
                "Unable to decrypt the tenant connection string. Make sure the Data Protection key ring is intact.",
                ex);
        }
    }
}
