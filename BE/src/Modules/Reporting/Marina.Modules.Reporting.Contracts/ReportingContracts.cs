namespace Marina.Modules.Reporting.Contracts;

/// <summary>Public contract surface of the Reporting module. Reads only from exposed SQL Views.</summary>
public static class ReportingContracts
{
    public const string ModuleName = "Reporting";
}

public sealed record AccountBalanceReportDto(
    int MoneyAccountId,
    string NameAr,
    byte AccountType,
    int? DepartmentId,
    string CurrencyCode,
    decimal OpeningBalance,
    decimal MovementTotal,
    decimal CurrentBalance);

public sealed record OutstandingInvoiceReportDto(
    int InvoiceId,
    int InvoiceNo,
    int DepartmentId,
    int? CustomerId,
    DateTime IssuedAt,
    decimal GrandTotal,
    decimal PaidTotal,
    decimal OutstandingAmount);

public sealed record OwnerBalanceReportDto(
    int OwnerId,
    decimal EarnedTotal,
    decimal PaidTotal,
    decimal Balance);

public sealed record AssetOverviewReportDto(
    int AssetId,
    string Name,
    string? RegistrationNo,
    byte Status,
    bool IsOperated,
    int AssetTypeId,
    string AssetTypeCode,
    string AssetTypeNameAr,
    int DepartmentId);

public sealed record ActiveMooringContractReportDto(
    int ContractId,
    string ContractNo,
    int AssetId,
    int OwnerId,
    byte BillingCycle,
    decimal RateAmount,
    DateTime StartDate,
    DateTime? EndDate,
    byte Status);
