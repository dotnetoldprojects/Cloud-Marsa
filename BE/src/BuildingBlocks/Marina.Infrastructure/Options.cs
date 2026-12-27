using System.Globalization;
using Microsoft.Data.SqlClient;

namespace Marina.Infrastructure;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public string Server { get; set; } = ".";

    /// <summary>"Windows" (Integrated Security) or "SqlLogin".</summary>
    public string Authentication { get; set; } = "Windows";

    public string? UserId { get; set; }

    public string? Password { get; set; }

    public bool TrustServerCertificate { get; set; } = true;

    public bool Encrypt { get; set; } = true;

    public string CatalogDatabase { get; set; } = "MarinaCatalog";

    /// <summary>Format string for tenant database names, e.g. "Marina_{0}".</summary>
    public string TenantDatabasePattern { get; set; } = "Marina_{0}";

    public int CommandTimeoutSeconds { get; set; } = 60;

    public string BuildConnectionString(string database)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = Server,
            InitialCatalog = database,
            Encrypt = Encrypt ? SqlConnectionEncryptOption.Mandatory : SqlConnectionEncryptOption.Optional,
            TrustServerCertificate = TrustServerCertificate,
            ConnectTimeout = 15,
            ApplicationName = "MarinaERP",
            CommandTimeout = CommandTimeoutSeconds
        };

        if (Authentication.Equals("SqlLogin", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(UserId) || Password is null)
            {
                throw new InvalidOperationException(
                    "Database:Authentication is 'SqlLogin' but Database:UserId or Database:Password is missing.");
            }

            builder.UserID = UserId;
            builder.Password = Password;
        }
        else
        {
            builder.IntegratedSecurity = true;
        }

        return builder.ConnectionString;
    }

    public string BuildTenantDatabaseName(string tenantCode)
    {
        if (string.IsNullOrWhiteSpace(tenantCode))
        {
            throw new ArgumentException("Tenant code is required.", nameof(tenantCode));
        }

        var name = string.Format(
            CultureInfo.InvariantCulture,
            TenantDatabasePattern,
            tenantCode.Trim().ToLowerInvariant());

        return SqlIdentifier.Validate(name);
    }
}

public sealed class ProvisioningOptions
{
    public const string SectionName = "Provisioning";

    public bool Enabled { get; set; } = true;

    public bool RunOnStartup { get; set; } = true;

    public TenantOptions DefaultTenant { get; set; } = new();

    public AdminOptions Admin { get; set; } = new();
}

public sealed class TenantOptions
{
    public string Code { get; set; } = "allulua";

    public string NameAr { get; set; } = "مرسى اللؤلؤة";

    public string NameEn { get; set; } = "Marsa Al-Lulua";

    public string TimeZoneId { get; set; } = "Asia/Riyadh";
}

public sealed class AdminOptions
{
    public string UserName { get; set; } = "admin";

    public string Password { get; set; } = "Admin@12345";

    public string FullNameAr { get; set; } = "مدير النظام";
}

public sealed class TenancyOptions
{
    public const string SectionName = "Tenancy";

    /// <summary>
    /// Development convenience: when no tid claim and no X-Tenant header are sent, fall back to the
    /// default tenant. Set to false when every call must identify its tenant explicitly.
    /// </summary>
    public bool AllowDefaultFallback { get; set; } = true;
}
