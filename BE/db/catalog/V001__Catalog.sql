-- ============================================================
-- Marina ERP - Catalog database (shared across tenants)
-- V001: Catalog schema and tenant registry
-- ============================================================

IF SCHEMA_ID(N'catalog') IS NULL EXEC(N'CREATE SCHEMA [catalog]');
GO

CREATE TABLE catalog.Tenants
(
    Id                        uniqueidentifier NOT NULL CONSTRAINT PK_Tenants PRIMARY KEY
                              CONSTRAINT DF_Tenants_Id DEFAULT (NEWSEQUENTIALID()),
    Code                      nvarchar(50)     NOT NULL,
    NameAr                    nvarchar(200)    NOT NULL,
    NameEn                    nvarchar(200)    NULL,
    ConnectionStringEncrypted nvarchar(max)    NULL,
    Status                    tinyint          NOT NULL CONSTRAINT DF_Tenants_Status DEFAULT (3),
    -- 1 = Active, 2 = Suspended, 3 = Provisioning
    TimeZoneId                nvarchar(100)    NOT NULL CONSTRAINT DF_Tenants_TimeZone DEFAULT (N'Asia/Riyadh'),
    SchemaVersion             nvarchar(50)     NULL,
    CreatedAt                 datetime2        NOT NULL CONSTRAINT DF_Tenants_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt                 datetime2        NULL,
    RowVer                    rowversion       NOT NULL,
    CONSTRAINT CK_Tenants_Status CHECK (Status IN (1, 2, 3)),
    CONSTRAINT CK_Tenants_Code CHECK (LEN(Code) > 0)
);
GO

CREATE UNIQUE INDEX UX_Tenants_Code ON catalog.Tenants(Code);
GO

CREATE TABLE catalog.TenantFeatures
(
    TenantId    uniqueidentifier NOT NULL,
    FeatureCode nvarchar(50)     NOT NULL,
    IsEnabled   bit              NOT NULL CONSTRAINT DF_TenantFeatures_IsEnabled DEFAULT (1),
    CONSTRAINT PK_TenantFeatures PRIMARY KEY (TenantId, FeatureCode),
    CONSTRAINT FK_TenantFeatures_Tenants FOREIGN KEY (TenantId) REFERENCES catalog.Tenants(Id)
);
GO
