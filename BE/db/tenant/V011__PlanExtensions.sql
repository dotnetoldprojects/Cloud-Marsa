-- ============================================================
-- V011: Plan extensions (technical plan section 14 + review)
--   - core.DocumentSequences (gapless numbering)
--   - core.OutboxMessages
--   - core.TenantSettings
--   - core.IdempotencyKeys
--   - sec.RefreshTokens + sec.Users.TokenVersion
--   - Ledger reversal columns
--   - Provider settlement traceability on MoneyTransactions
--   - Owner / Commission payout tables
--   - RowVer for optimistic concurrency on mutable tables
-- ============================================================

-- ------------------------------------------------------------
-- 1) Gapless document sequences (locked with UPDLOCK inside the business transaction)
-- ------------------------------------------------------------
CREATE TABLE core.DocumentSequences
(
    DocType   nvarchar(30) NOT NULL,
    Prefix    nvarchar(20) NULL,
    NextValue bigint       NOT NULL CONSTRAINT DF_DocumentSequences_NextValue DEFAULT (1),
    UpdatedAt datetime2    NOT NULL CONSTRAINT DF_DocumentSequences_UpdatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_DocumentSequences PRIMARY KEY (DocType)
);
GO

-- ------------------------------------------------------------
-- 2) Transactional outbox (enabled in a later phase)
-- ------------------------------------------------------------
CREATE TABLE core.OutboxMessages
(
    Id            bigint        IDENTITY(1,1) NOT NULL CONSTRAINT PK_OutboxMessages PRIMARY KEY,
    EventType     nvarchar(200) NOT NULL,
    AggregateType nvarchar(100) NULL,
    AggregateId   nvarchar(50)  NULL,
    Payload       nvarchar(max) NOT NULL,
    OccurredAt    datetime2     NOT NULL CONSTRAINT DF_OutboxMessages_OccurredAt DEFAULT (SYSUTCDATETIME()),
    ProcessedAt   datetime2     NULL,
    Attempts      int           NOT NULL CONSTRAINT DF_OutboxMessages_Attempts DEFAULT (0),
    NextAttemptAt datetime2     NULL,
    LastError     nvarchar(1000) NULL,
    RowVer        rowversion    NOT NULL
);
GO
CREATE INDEX IX_OutboxMessages_Pending ON core.OutboxMessages(ProcessedAt, NextAttemptAt);
GO

-- ------------------------------------------------------------
-- 3) Tenant settings (company data, national address, billing settings)
-- ------------------------------------------------------------
CREATE TABLE core.TenantSettings
(
    Id                     int           NOT NULL,
    CompanyNameAr          nvarchar(200) NOT NULL,
    CompanyNameEn          nvarchar(200) NULL,
    TaxRegistrationNo      nvarchar(30)  NULL,
    CommercialRegistrationNo nvarchar(30) NULL,
    NationalAddress        nvarchar(300) NULL,
    Phone                  nvarchar(30)  NULL,
    Email                  nvarchar(150) NULL,
    CurrencyCode           char(3)       NOT NULL CONSTRAINT DF_TenantSettings_Currency DEFAULT ('SAR'),
    TimeZoneId             nvarchar(100) NOT NULL CONSTRAINT DF_TenantSettings_TimeZone DEFAULT (N'Asia/Riyadh'),
    PricesIncludeTax       bit           NOT NULL CONSTRAINT DF_TenantSettings_PricesIncludeTax DEFAULT (0),
    UpdatedAt              datetime2     NOT NULL CONSTRAINT DF_TenantSettings_UpdatedAt DEFAULT (SYSUTCDATETIME()),
    RowVer                 rowversion    NOT NULL,
    CONSTRAINT PK_TenantSettings PRIMARY KEY (Id),
    CONSTRAINT CK_TenantSettings_Singleton CHECK (Id = 1)
);
GO

-- ------------------------------------------------------------
-- 4) Idempotency keys (POST with Idempotency-Key header)
-- ------------------------------------------------------------
CREATE TABLE core.IdempotencyKeys
(
    Id             bigint        IDENTITY(1,1) NOT NULL CONSTRAINT PK_IdempotencyKeys PRIMARY KEY,
    [Key]          nvarchar(100) NOT NULL,
    RequestHash    binary(32)    NOT NULL,
    ResponseStatus int           NULL,
    ResponseBody   nvarchar(max) NULL,
    CreatedAt      datetime2     NOT NULL CONSTRAINT DF_IdempotencyKeys_CreatedAt DEFAULT (SYSUTCDATETIME()),
    ExpiresAt      datetime2     NOT NULL
);
GO
CREATE UNIQUE INDEX UX_IdempotencyKeys_Key ON core.IdempotencyKeys([Key]);
GO

-- ------------------------------------------------------------
-- 5) Refresh tokens (rotation + reuse detection) and token version
-- ------------------------------------------------------------
CREATE TABLE sec.RefreshTokens
(
    Id                 bigint           IDENTITY(1,1) NOT NULL CONSTRAINT PK_RefreshTokens PRIMARY KEY,
    UserId             int              NOT NULL,
    TokenHash          binary(32)       NOT NULL,
    FamilyId           uniqueidentifier NOT NULL,
    ExpiresAt          datetime2        NOT NULL,
    CreatedAt          datetime2        NOT NULL CONSTRAINT DF_RefreshTokens_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedByIp        nvarchar(45)     NULL,
    RevokedAt          datetime2        NULL,
    RevokedByIp        nvarchar(45)     NULL,
    RevokeReason       nvarchar(100)    NULL,
    ReplacedByTokenId  bigint           NULL,
    CONSTRAINT FK_RefreshTokens_Users FOREIGN KEY (UserId) REFERENCES sec.Users(Id),
    CONSTRAINT FK_RefreshTokens_ReplacedBy FOREIGN KEY (ReplacedByTokenId) REFERENCES sec.RefreshTokens(Id)
);
GO
CREATE UNIQUE INDEX UX_RefreshTokens_TokenHash ON sec.RefreshTokens(TokenHash);
CREATE INDEX IX_RefreshTokens_User ON sec.RefreshTokens(UserId, ExpiresAt);
GO

ALTER TABLE sec.Users ADD TokenVersion int NOT NULL CONSTRAINT DF_Users_TokenVersion DEFAULT (0);
GO

-- ------------------------------------------------------------
-- 6) Ledger reversals (credit notes / cancellations)
-- ------------------------------------------------------------
ALTER TABLE fin.CommissionLedger ADD EntryType tinyint NOT NULL CONSTRAINT DF_CommissionLedger_EntryType DEFAULT (1);
ALTER TABLE fin.CommissionLedger ADD ReversedEntryId bigint NULL;
GO
ALTER TABLE fin.CommissionLedger ADD CONSTRAINT FK_CommissionLedger_ReversedEntry FOREIGN KEY (ReversedEntryId) REFERENCES fin.CommissionLedger(Id);
ALTER TABLE fin.CommissionLedger ADD CONSTRAINT CK_CommissionLedger_EntryType CHECK (EntryType IN (1, 2));
GO

ALTER TABLE fin.RevenueShareLedger ADD EntryType tinyint NOT NULL CONSTRAINT DF_RevenueShareLedger_EntryType DEFAULT (1);
ALTER TABLE fin.RevenueShareLedger ADD ReversedEntryId bigint NULL;
GO
ALTER TABLE fin.RevenueShareLedger ADD CONSTRAINT FK_RevenueShareLedger_ReversedEntry FOREIGN KEY (ReversedEntryId) REFERENCES fin.RevenueShareLedger(Id);
ALTER TABLE fin.RevenueShareLedger ADD CONSTRAINT CK_RevenueShareLedger_EntryType CHECK (EntryType IN (1, 2));
GO

-- ------------------------------------------------------------
-- 7) Provider settlement traceability on MoneyTransactions
-- ------------------------------------------------------------
ALTER TABLE fin.MoneyTransactions ADD ProviderSettlementId int NULL;
GO
ALTER TABLE fin.MoneyTransactions ADD CONSTRAINT FK_MoneyTransactions_ProviderSettlements FOREIGN KEY (ProviderSettlementId) REFERENCES fin.ProviderSettlements(Id);
GO
ALTER TABLE fin.MoneyTransactions DROP CONSTRAINT CK_MoneyTx_SingleSource;
GO
ALTER TABLE fin.MoneyTransactions ADD CONSTRAINT CK_MoneyTx_SingleSource CHECK
(
    (CASE WHEN PaymentId            IS NOT NULL THEN 1 ELSE 0 END +
     CASE WHEN ExpensePaymentId     IS NOT NULL THEN 1 ELSE 0 END +
     CASE WHEN ProviderSettlementId IS NOT NULL THEN 1 ELSE 0 END) <= 1
);
GO
CREATE INDEX IX_MoneyTx_ProviderSettlement ON fin.MoneyTransactions(ProviderSettlementId);
GO

-- ------------------------------------------------------------
-- 8) Owner payouts (payout of revenue share ledger entries)
-- ------------------------------------------------------------
CREATE TABLE fin.OwnerPayouts
(
    Id              int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_OwnerPayouts PRIMARY KEY,
    OwnerId         int           NOT NULL,
    MoneyAccountId  int           NOT NULL,
    PaymentMethodId int           NOT NULL,
    Amount          decimal(18,2) NOT NULL,
    PaidAt          datetime2     NOT NULL,
    ReferenceNo     nvarchar(100) NULL,
    Notes           nvarchar(500) NULL,
    CreatedBy       int           NULL,
    CreatedAt       datetime2     NOT NULL CONSTRAINT DF_OwnerPayouts_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT FK_OwnerPayouts_AssetOwners FOREIGN KEY (OwnerId) REFERENCES ops.AssetOwners(Id),
    CONSTRAINT FK_OwnerPayouts_MoneyAccounts FOREIGN KEY (MoneyAccountId) REFERENCES fin.MoneyAccounts(Id),
    CONSTRAINT FK_OwnerPayouts_PaymentMethods FOREIGN KEY (PaymentMethodId) REFERENCES fin.PaymentMethods(Id),
    CONSTRAINT FK_OwnerPayouts_Users FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id),
    CONSTRAINT CK_OwnerPayouts_Amount CHECK (Amount > 0)
);
GO
CREATE TABLE fin.OwnerPayoutLines
(
    PayoutId              int           NOT NULL,
    RevenueShareLedgerId  bigint        NOT NULL,
    Amount                decimal(18,2) NOT NULL,
    CONSTRAINT PK_OwnerPayoutLines PRIMARY KEY (PayoutId, RevenueShareLedgerId),
    CONSTRAINT FK_OwnerPayoutLines_Payouts FOREIGN KEY (PayoutId) REFERENCES fin.OwnerPayouts(Id),
    CONSTRAINT FK_OwnerPayoutLines_Ledger FOREIGN KEY (RevenueShareLedgerId) REFERENCES fin.RevenueShareLedger(Id)
);
GO
CREATE UNIQUE INDEX UX_OwnerPayoutLines_Ledger ON fin.OwnerPayoutLines(RevenueShareLedgerId);
GO

-- ------------------------------------------------------------
-- 9) Commission payouts (cashiers / drivers)
-- ------------------------------------------------------------
CREATE TABLE fin.CommissionPayouts
(
    Id              int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_CommissionPayouts PRIMARY KEY,
    RecipientKind   tinyint       NOT NULL, -- 1 cashier internal, 2 cashier external, 3 driver
    UserId          int           NULL,
    DriverId        int           NULL,
    MoneyAccountId  int           NOT NULL,
    PaymentMethodId int           NOT NULL,
    Amount          decimal(18,2) NOT NULL,
    PaidAt          datetime2     NOT NULL,
    ReferenceNo     nvarchar(100) NULL,
    Notes           nvarchar(500) NULL,
    CreatedBy       int           NULL,
    CreatedAt       datetime2     NOT NULL CONSTRAINT DF_CommissionPayouts_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT FK_CommissionPayouts_Users FOREIGN KEY (UserId) REFERENCES sec.Users(Id),
    CONSTRAINT FK_CommissionPayouts_Drivers FOREIGN KEY (DriverId) REFERENCES ops.Drivers(Id),
    CONSTRAINT FK_CommissionPayouts_MoneyAccounts FOREIGN KEY (MoneyAccountId) REFERENCES fin.MoneyAccounts(Id),
    CONSTRAINT FK_CommissionPayouts_PaymentMethods FOREIGN KEY (PaymentMethodId) REFERENCES fin.PaymentMethods(Id),
    CONSTRAINT FK_CommissionPayouts_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id),
    CONSTRAINT CK_CommissionPayouts_RecipientKind CHECK (RecipientKind IN (1, 2, 3)),
    CONSTRAINT CK_CommissionPayouts_Amount CHECK (Amount > 0)
);
GO
CREATE TABLE fin.CommissionPayoutLines
(
    PayoutId            int           NOT NULL,
    CommissionLedgerId  bigint        NOT NULL,
    Amount              decimal(18,2) NOT NULL,
    CONSTRAINT PK_CommissionPayoutLines PRIMARY KEY (PayoutId, CommissionLedgerId),
    CONSTRAINT FK_CommissionPayoutLines_Payouts FOREIGN KEY (PayoutId) REFERENCES fin.CommissionPayouts(Id),
    CONSTRAINT FK_CommissionPayoutLines_Ledger FOREIGN KEY (CommissionLedgerId) REFERENCES fin.CommissionLedger(Id)
);
GO
CREATE UNIQUE INDEX UX_CommissionPayoutLines_Ledger ON fin.CommissionPayoutLines(CommissionLedgerId);
GO

-- ------------------------------------------------------------
-- 10) RowVer for optimistic concurrency (plan section 7.6 / API ETag)
-- ------------------------------------------------------------
ALTER TABLE core.Departments ADD RowVer rowversion NOT NULL;
ALTER TABLE core.DocumentTypes ADD RowVer rowversion NOT NULL;
ALTER TABLE core.TaxRates ADD RowVer rowversion NOT NULL;
ALTER TABLE hr.Employees ADD RowVer rowversion NOT NULL;
ALTER TABLE crm.Customers ADD RowVer rowversion NOT NULL;
ALTER TABLE [proc].Suppliers ADD RowVer rowversion NOT NULL;
ALTER TABLE sec.Roles ADD RowVer rowversion NOT NULL;
ALTER TABLE ops.Drivers ADD RowVer rowversion NOT NULL;
ALTER TABLE ops.AssetTypes ADD RowVer rowversion NOT NULL;
ALTER TABLE ops.AssetOwnerships ADD RowVer rowversion NOT NULL;
ALTER TABLE ops.MooringContracts ADD RowVer rowversion NOT NULL;
ALTER TABLE ops.Rentals ADD RowVer rowversion NOT NULL;
ALTER TABLE pricing.PriceListItems ADD RowVer rowversion NOT NULL;
ALTER TABLE pricing.CommissionRules ADD RowVer rowversion NOT NULL;
ALTER TABLE pricing.RevenueShareRules ADD RowVer rowversion NOT NULL;
ALTER TABLE pricing.ServiceItems ADD RowVer rowversion NOT NULL;
ALTER TABLE pricing.ServiceItemPrices ADD RowVer rowversion NOT NULL;
ALTER TABLE pricing.DiscountPrograms ADD RowVer rowversion NOT NULL;
ALTER TABLE fin.PaymentMethods ADD RowVer rowversion NOT NULL;
ALTER TABLE fin.MoneyAccounts ADD RowVer rowversion NOT NULL;
ALTER TABLE fin.CashierShifts ADD RowVer rowversion NOT NULL;
ALTER TABLE fin.Payments ADD RowVer rowversion NOT NULL;
ALTER TABLE fin.ExpenseCategories ADD RowVer rowversion NOT NULL;
GO
