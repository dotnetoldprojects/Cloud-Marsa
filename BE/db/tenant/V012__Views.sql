-- ============================================================
-- V012: Read models / views exposed by modules
-- ============================================================

CREATE OR ALTER VIEW fin.vw_AccountBalances
AS
SELECT
    a.Id AS MoneyAccountId,
    a.NameAr,
    a.AccountType,
    a.DepartmentId,
    a.CurrencyCode,
    a.OpeningBalance,
    ISNULL(t.MovementTotal, 0) AS MovementTotal,
    a.OpeningBalance + ISNULL(t.MovementTotal, 0) AS CurrentBalance
FROM fin.MoneyAccounts a
OUTER APPLY
(
    SELECT SUM(m.Amount) AS MovementTotal
    FROM fin.MoneyTransactions m
    WHERE m.MoneyAccountId = a.Id
) t;
GO

CREATE OR ALTER VIEW fin.vw_OutstandingInvoices
AS
SELECT
    i.Id AS InvoiceId,
    i.InvoiceNo,
    i.DepartmentId,
    i.CustomerId,
    i.IssuedAt,
    i.GrandTotal,
    ISNULL(p.PaidTotal, 0) AS PaidTotal,
    i.GrandTotal - ISNULL(p.PaidTotal, 0) AS OutstandingAmount
FROM fin.Invoices i
OUTER APPLY
(
    SELECT SUM(pay.Amount) AS PaidTotal
    FROM fin.Payments pay
    WHERE pay.InvoiceId = i.Id AND pay.Status = 2
) p
WHERE i.Status = 2;
GO

CREATE OR ALTER VIEW ops.vw_Assets
AS
SELECT
    a.Id AS AssetId,
    a.Name,
    a.RegistrationNo,
    a.Status,
    a.IsOperated,
    t.Id AS AssetTypeId,
    t.Code AS AssetTypeCode,
    t.NameAr AS AssetTypeNameAr,
    t.DepartmentId
FROM ops.Assets a
INNER JOIN ops.AssetTypes t ON t.Id = a.AssetTypeId;
GO

CREATE OR ALTER VIEW ops.vw_ActiveMooringContracts
AS
SELECT
    c.Id AS ContractId,
    c.ContractNo,
    c.AssetId,
    c.OwnerId,
    c.BillingCycle,
    c.RateAmount,
    c.StartDate,
    c.EndDate,
    c.Status
FROM ops.MooringContracts c
WHERE c.Status = 1;
GO

CREATE OR ALTER VIEW fin.vw_OwnerBalances
AS
SELECT
    o.OwnerId,
    ISNULL(e.EarnedTotal, 0) AS EarnedTotal,
    ISNULL(p.PaidTotal, 0) AS PaidTotal,
    ISNULL(e.EarnedTotal, 0) - ISNULL(p.PaidTotal, 0) AS Balance
FROM
(
    SELECT DISTINCT OwnerId FROM fin.RevenueShareLedger
) o
OUTER APPLY
(
    SELECT SUM(CASE WHEN l.EntryType = 1 THEN l.ShareAmount ELSE -l.ShareAmount END) AS EarnedTotal
    FROM fin.RevenueShareLedger l
    WHERE l.OwnerId = o.OwnerId
) e
OUTER APPLY
(
    SELECT SUM(pl.Amount) AS PaidTotal
    FROM fin.OwnerPayoutLines pl
    INNER JOIN fin.RevenueShareLedger l ON l.Id = pl.RevenueShareLedgerId
    WHERE l.OwnerId = o.OwnerId
) p;
GO
