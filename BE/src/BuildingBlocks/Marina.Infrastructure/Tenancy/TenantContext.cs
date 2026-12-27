using Marina.Application.Abstractions;

namespace Marina.Infrastructure.Tenancy;

public sealed class TenantContext : ITenantContext
{
    public bool IsResolved { get; private set; }

    public Guid TenantId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string NameAr { get; private set; } = string.Empty;

    public string? NameEn { get; private set; }

    public string TimeZoneId { get; private set; } = "Asia/Riyadh";

    internal string ConnectionString { get; private set; } = string.Empty;

    internal void Set(
        Guid tenantId,
        string code,
        string nameAr,
        string? nameEn,
        string timeZoneId,
        string connectionString)
    {
        TenantId = tenantId;
        Code = code;
        NameAr = nameAr;
        NameEn = nameEn;
        TimeZoneId = timeZoneId;
        ConnectionString = connectionString;
        IsResolved = true;
    }
}
