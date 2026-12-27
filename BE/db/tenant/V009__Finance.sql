-- ============================================================
-- V009: fin schema (Finance module)
-- Foreign keys are added in V010.
-- ============================================================

CREATE TABLE fin.PaymentMethods
(
    Id                  int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_PaymentMethods PRIMARY KEY,
    Code                nvarchar(20) NOT NULL,
    NameAr              nvarchar(50) NOT NULL,
    Kind                tinyint      NOT NULL, -- 1 cash, 2 card, 3 bank transfer, 4 provider (BNPL)
    RequiresReference   bit          NOT NULL CONSTRAINT DF_PaymentMethods_RequiresReference DEFAULT (0),
    IsActive            bit          NOT NULL CONSTRAINT DF_PaymentMethods_IsActive DEFAULT (1),
    CONSTRAINT CK_PaymentMethods_Kind CHECK (Kind IN (1, 2, 3, 4))
);
GO

CREATE TABLE fin.MoneyAccounts
(
    Id             int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_MoneyAccounts PRIMARY KEY,
    AccountType    tinyint       NOT NULL, -- 1 treasury/cash drawer, 2 bank, 3 provider wallet
    NameAr         nvarchar(80)  NOT NULL,
    CurrencyCode   char(3)       NOT NULL CONSTRAINT DF_MoneyAccounts_CurrencyCode DEFAULT ('SAR'),
    DepartmentId   int           NULL,
    OwnerUserId    int           NULL,
    BankName       nvarchar(80)  NULL,
    Iban           nvarchar(34)  NULL,
    OpeningBalance decimal(18,2) NOT NULL CONSTRAINT DF_MoneyAccounts_OpeningBalance DEFAULT (0),
    IsActive       bit           NOT NULL CONSTRAINT DF_MoneyAccounts_IsActive DEFAULT (1),
    CONSTRAINT CK_MoneyAccounts_AccountType CHECK (AccountType IN (1, 2, 3))
);
GO

CREATE TABLE fin.CashierShifts
(
    Id                int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_CashierShifts PRIMARY KEY,
    UserId            int           NOT NULL,
    MoneyAccountId    int           NOT NULL,
    StartedAt         datetime2     NOT NULL,
    ClosedAt          datetime2     NULL,
    OpeningCash       decimal(18,2) NOT NULL CONSTRAINT DF_CashierShifts_OpeningCash DEFAULT (0),
    ClosingCashCounted decimal(18,2) NULL,
    Notes             nvarchar(500) NULL
);
GO

CREATE TABLE fin.Invoices
(
    Id                 int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Invoices PRIMARY KEY,
    InvoiceNo          int           NOT NULL,
    InvoiceType        tinyint       NOT NULL CONSTRAINT DF_Invoices_InvoiceType DEFAULT (1), -- 1 sale, 2 credit note
    OriginalInvoiceId  int           NULL,
    MooringContractId  int           NULL,
    DepartmentId       int           NOT NULL,
    CustomerId         int           NULL, -- null = walk-in
    IssuedAt           datetime2     NOT NULL,
    Status             tinyint       NOT NULL CONSTRAINT DF_Invoices_Status DEFAULT (1), -- 1 draft, 2 issued, 3 void
    NetTotal           decimal(18,2) NOT NULL CONSTRAINT DF_Invoices_NetTotal DEFAULT (0),
    DiscountTotal      decimal(18,2) NOT NULL CONSTRAINT DF_Invoices_DiscountTotal DEFAULT (0),
    VatTotal           decimal(18,2) NOT NULL CONSTRAINT DF_Invoices_VatTotal DEFAULT (0),
    GrandTotal         decimal(18,2) NOT NULL CONSTRAINT DF_Invoices_GrandTotal DEFAULT (0),
    Notes              nvarchar(500) NULL,
    CreatedAt          datetime2     NOT NULL CONSTRAINT DF_Invoices_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedBy          int           NULL,
    RowVer             rowversion    NOT NULL,
    CONSTRAINT CK_Invoices_InvoiceType CHECK (InvoiceType IN (1, 2)),
    CONSTRAINT CK_Invoices_Status CHECK (Status IN (1, 2, 3))
);
GO

CREATE TABLE fin.InvoiceLines
(
    Id                  int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_InvoiceLines PRIMARY KEY,
    InvoiceId           int           NOT NULL,
    LineKind            tinyint       NOT NULL, -- 1 trip, 2 rental, 3 mooring, 4 service item, 5 overtime, 6 booking cancellation fee
    SourceLineId        int           NULL,
    TicketId            int           NULL,
    RentalId            int           NULL,
    ServiceItemId       int           NULL,
    PriceListItemId     int           NULL, -- traceability only
    DurationMinutes     int           NULL,
    PeriodFrom          date          NULL,
    PeriodTo            date          NULL,
    Description         nvarchar(250) NULL,
    Quantity            decimal(18,3) NOT NULL CONSTRAINT DF_InvoiceLines_Quantity DEFAULT (1),
    UnitPrice           decimal(18,2) NOT NULL,
    DiscountProgramId   int           NULL,
    DiscountAmount      decimal(18,2) NOT NULL CONSTRAINT DF_InvoiceLines_DiscountAmount DEFAULT (0),
    NetAmount           decimal(18,2) NOT NULL,
    TaxRateId           int           NULL,
    VatPercent          decimal(5,2)  NOT NULL CONSTRAINT DF_InvoiceLines_VatPercent DEFAULT (0),
    VatAmount           decimal(18,2) NOT NULL CONSTRAINT DF_InvoiceLines_VatAmount DEFAULT (0),
    LineTotal           decimal(18,2) NOT NULL
);
GO

CREATE TABLE fin.Payments
(
    Id             int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
    InvoiceId      int           NULL,
    BookingId      int           NULL,
    PaymentMethodId int          NOT NULL,
    Amount         decimal(18,2) NOT NULL, -- negative = refund
    PaidAt         datetime2     NOT NULL,
    ReferenceNo    nvarchar(100) NULL,
    MoneyAccountId int           NULL, -- null while pending (e.g. BNPL)
    ShiftId        int           NULL,
    ReceivedBy     int           NULL,
    Status         tinyint       NOT NULL CONSTRAINT DF_Payments_Status DEFAULT (2), -- 1 pending, 2 confirmed, 3 failed
    Notes          nvarchar(250) NULL,
    CONSTRAINT CK_Payments_Status CHECK (Status IN (1, 2, 3))
);
GO

CREATE TABLE fin.MoneyTransactions
(
    Id                bigint          IDENTITY(1,1) NOT NULL CONSTRAINT PK_MoneyTransactions PRIMARY KEY,
    MoneyAccountId    int             NOT NULL,
    Amount            decimal(18,2)   NOT NULL, -- signed: + in, - out
    TransactionType   tinyint         NOT NULL, -- 1 payment, 2 expense, 3 other income, 4 account transfer, 5 settlement, 6 refund, 7 adjustment
    PaymentId         int             NULL,
    ExpensePaymentId  int             NULL,
    TransferGroupId   uniqueidentifier NULL,
    Description       nvarchar(255)   NULL,
    OccurredAt        datetime2       NOT NULL,
    CreatedBy         int             NULL,
    CONSTRAINT CK_MoneyTransactions_TransactionType CHECK (TransactionType BETWEEN 1 AND 7)
);
GO

CREATE TABLE fin.ProviderSettlements
(
    Id              int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProviderSettlements PRIMARY KEY,
    PaymentMethodId int           NOT NULL,
    FromAccountId   int           NOT NULL, -- provider wallet
    ToBankAccountId int           NOT NULL,
    GrossAmount     decimal(18,2) NOT NULL,
    FeeAmount       decimal(18,2) NOT NULL CONSTRAINT DF_ProviderSettlements_FeeAmount DEFAULT (0),
    NetAmount       decimal(18,2) NOT NULL,
    SettledOn       date          NOT NULL,
    ReferenceNo     nvarchar(100) NULL,
    Notes           nvarchar(250) NULL
);
GO

CREATE TABLE fin.SettlementPayments
(
    SettlementId int NOT NULL,
    PaymentId    int NOT NULL,
    CONSTRAINT PK_SettlementPayments PRIMARY KEY (SettlementId, PaymentId)
);
GO

CREATE TABLE fin.CommissionLedger
(
    Id               bigint        IDENTITY(1,1) NOT NULL CONSTRAINT PK_CommissionLedger PRIMARY KEY,
    InvoiceLineId    int           NOT NULL,
    RecipientKind    tinyint       NOT NULL, -- 1 cashier internal, 2 cashier external, 3 driver
    UserId           int           NULL,
    DriverId         int           NULL,
    RuleId           int           NULL, -- traceability only
    CalcMethod       tinyint       NOT NULL, -- 1 percent of net, 2 fixed amount
    RuleValue        decimal(18,2) NOT NULL,
    BaseAmount       decimal(18,2) NOT NULL,
    CommissionAmount decimal(18,2) NOT NULL,
    CreatedAt        datetime2     NOT NULL CONSTRAINT DF_CommissionLedger_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO

CREATE TABLE fin.RevenueShareLedger
(
    Id                bigint        IDENTITY(1,1) NOT NULL CONSTRAINT PK_RevenueShareLedger PRIMARY KEY,
    InvoiceLineId     int           NOT NULL,
    OwnerId           int           NOT NULL,
    RuleId            int           NULL, -- traceability only
    OwnershipPercent  decimal(5,2)  NOT NULL,
    MarinaSharePercent decimal(5,2) NOT NULL,
    BaseAmount        decimal(18,2) NOT NULL,
    ShareAmount       decimal(18,2) NOT NULL,
    CreatedAt         datetime2     NOT NULL CONSTRAINT DF_RevenueShareLedger_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO

CREATE TABLE fin.ExpenseCategories
(
    Id       int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_ExpenseCategories PRIMARY KEY,
    ParentId int           NULL,
    Code     nvarchar(20)  NOT NULL,
    NameAr   nvarchar(100) NOT NULL,
    IsActive bit           NOT NULL CONSTRAINT DF_ExpenseCategories_IsActive DEFAULT (1)
);
GO

CREATE TABLE fin.Expenses
(
    Id                int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Expenses PRIMARY KEY,
    ExpenseNo         int           NOT NULL,
    CategoryId        int           NOT NULL,
    SupplierId        int           NULL,
    DepartmentId      int           NULL, -- null = shared overhead
    AssetId           int           NULL,
    MaintenanceId     int           NULL,
    ExpenseDate       date          NOT NULL,
    Description       nvarchar(250) NOT NULL,
    SupplierInvoiceNo nvarchar(50)  NULL,
    NetAmount         decimal(18,2) NOT NULL,
    TaxRateId         int           NULL,
    VatPercent        decimal(5,2)  NOT NULL CONSTRAINT DF_Expenses_VatPercent DEFAULT (0),
    VatAmount         decimal(18,2) NOT NULL CONSTRAINT DF_Expenses_VatAmount DEFAULT (0),
    TotalAmount       decimal(18,2) NOT NULL,
    IsValidTaxInvoice bit           NOT NULL CONSTRAINT DF_Expenses_IsValidTaxInvoice DEFAULT (0),
    Status            tinyint       NOT NULL CONSTRAINT DF_Expenses_Status DEFAULT (1), -- 1 draft, 2 approved, 3 void
    ApprovedBy        int           NULL,
    ApprovedAt        datetime2     NULL,
    CreatedAt         datetime2     NOT NULL CONSTRAINT DF_Expenses_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedBy         int           NULL,
    RowVer            rowversion    NOT NULL,
    CONSTRAINT CK_Expenses_Status CHECK (Status IN (1, 2, 3))
);
GO

CREATE TABLE fin.ExpensePayments
(
    Id              int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_ExpensePayments PRIMARY KEY,
    ExpenseId       int           NOT NULL,
    PaymentMethodId int           NOT NULL,
    MoneyAccountId  int           NOT NULL,
    Amount          decimal(18,2) NOT NULL,
    PaidAt          datetime2     NOT NULL,
    ReferenceNo     nvarchar(100) NULL,
    ShiftId         int           NULL,
    PaidBy          int           NULL
);
GO
