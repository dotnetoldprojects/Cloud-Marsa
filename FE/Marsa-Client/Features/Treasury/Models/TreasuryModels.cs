namespace Marsa.Client.Features.Treasury.Models;

public sealed record MoneyAccountDto(
    int Id, byte AccountType, string NameAr, string CurrencyCode,
    int? DepartmentId, decimal OpeningBalance, decimal CurrentBalance,
    string? BankName, string? Iban, bool IsActive);

public sealed record CashierShiftDto(
    int Id, int UserId, int MoneyAccountId,
    DateTime StartedAt, DateTime? ClosedAt,
    decimal OpeningCash, decimal? ClosingCashCounted, string? Notes, bool IsOpen);

public sealed record ExpenseDto(
    int Id, int ExpenseNo, int CategoryId, int? SupplierId,
    DateTime ExpenseDate, string Description, decimal NetAmount,
    decimal VatAmount, decimal TotalAmount, byte Status);

public sealed record ExpensePageDto(IReadOnlyList<ExpenseDto> Items, int Page, int PageSize, int Total);
