-- ============================================================
-- V008: pricing schema (Pricing module)
-- ============================================================

CREATE TABLE pricing.Durations
(
    Id       int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_Durations PRIMARY KEY,
    Minutes  int          NOT NULL,
    NameAr   nvarchar(50) NOT NULL,
    IsActive bit          NOT NULL CONSTRAINT DF_Durations_IsActive DEFAULT (1),
    CONSTRAINT CK_Durations_Minutes CHECK (Minutes > 0)
);
GO

CREATE TABLE pricing.PriceListItems
(
    Id                    int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_PriceListItems PRIMARY KEY,
    AssetTypeId           int           NOT NULL,
    AssetId               int           NULL, -- asset-specific override
    DurationId            int           NOT NULL,
    Amount                decimal(18,2) NOT NULL,
    OvertimeRatePerMinute decimal(18,2) NULL,
    EffectiveFrom         date          NOT NULL,
    EffectiveTo           date          NULL,
    CreatedAt             datetime2     NOT NULL CONSTRAINT DF_PriceListItems_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedBy             int           NULL
);
GO

CREATE TABLE pricing.CommissionRules
(
    Id            int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_CommissionRules PRIMARY KEY,
    AppliesTo     tinyint       NOT NULL, -- 1 cashier internal, 2 cashier external, 3 driver
    AssetTypeId   int           NULL,
    AssetId       int           NULL,
    DurationId    int           NULL,
    CalcMethod    tinyint       NOT NULL, -- 1 percent of net, 2 fixed amount
    Value         decimal(18,2) NOT NULL,
    EffectiveFrom date          NOT NULL,
    EffectiveTo   date          NULL,
    CONSTRAINT CK_CommissionRules_AppliesTo CHECK (AppliesTo IN (1, 2, 3)),
    CONSTRAINT CK_CommissionRules_CalcMethod CHECK (CalcMethod IN (1, 2))
);
GO

CREATE TABLE pricing.RevenueShareRules
(
    Id                int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_RevenueShareRules PRIMARY KEY,
    AssetTypeId       int          NULL,
    AssetId           int          NULL,
    MarinaSharePercent decimal(5,2) NOT NULL,
    EffectiveFrom     date         NOT NULL,
    EffectiveTo       date         NULL
);
GO

CREATE TABLE pricing.ServiceCategories
(
    Id     int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_ServiceCategories PRIMARY KEY,
    NameAr nvarchar(80) NOT NULL
);
GO

CREATE TABLE pricing.ServiceItems
(
    Id                    int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_ServiceItems PRIMARY KEY,
    CategoryId            int           NULL,
    DepartmentId          int           NULL, -- null = available in both departments
    ItemKind              tinyint       NOT NULL CONSTRAINT DF_ServiceItems_ItemKind DEFAULT (1), -- 1 add-on, 2 companion
    CountsTowardCapacity  bit           NOT NULL CONSTRAINT DF_ServiceItems_CountsTowardCapacity DEFAULT (0),
    NameAr                nvarchar(100) NOT NULL,
    NameEn                nvarchar(100) NULL,
    TaxRateId             int           NULL,
    IsActive              bit           NOT NULL CONSTRAINT DF_ServiceItems_IsActive DEFAULT (1),
    CONSTRAINT CK_ServiceItems_ItemKind CHECK (ItemKind IN (1, 2))
);
GO

CREATE TABLE pricing.ServiceItemPrices
(
    Id            int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_ServiceItemPrices PRIMARY KEY,
    ServiceItemId int           NOT NULL,
    DurationId    int           NULL, -- null = same price for any duration
    Amount        decimal(18,2) NOT NULL,
    EffectiveFrom date          NOT NULL,
    EffectiveTo   date          NULL
);
GO

CREATE TABLE pricing.DiscountPrograms
(
    Id                   int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_DiscountPrograms PRIMARY KEY,
    NameAr               nvarchar(100) NOT NULL,
    CustomerId           int           NULL, -- null = general promotion
    DepartmentId         int           NULL,
    Method               tinyint       NOT NULL, -- 1 percent, 2 fixed amount
    Value                decimal(18,2) NOT NULL,
    ValidFrom            date          NOT NULL,
    ValidTo              date          NULL,
    RequiredPermissionId int           NULL,
    IsActive             bit           NOT NULL CONSTRAINT DF_DiscountPrograms_IsActive DEFAULT (1),
    CONSTRAINT CK_DiscountPrograms_Method CHECK (Method IN (1, 2))
);
GO
