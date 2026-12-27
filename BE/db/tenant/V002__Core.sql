-- ============================================================
-- V002: core schema (Platform module)
-- ============================================================

CREATE TABLE core.Departments
(
    Id       int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Departments PRIMARY KEY,
    Code     nvarchar(20)  NOT NULL,
    NameAr   nvarchar(80)  NOT NULL,
    NameEn   nvarchar(80)  NULL,
    IsActive bit           NOT NULL CONSTRAINT DF_Departments_IsActive DEFAULT (1)
);
GO

CREATE TABLE core.Parties
(
    Id                int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Parties PRIMARY KEY,
    PartyKind         tinyint       NOT NULL, -- 1 = individual, 2 = company
    FullNameAr        nvarchar(150) NOT NULL,
    FullNameEn        nvarchar(150) NULL,
    NationalIdType    tinyint       NULL,     -- 1 = national id, 2 = iqama, 3 = passport
    NationalId        nvarchar(30)  NULL,
    NationalIdExpiry  date          NULL,
    BirthDate         date          NULL,
    Mobile            nvarchar(20)  NULL,
    Email             nvarchar(150) NULL,
    Address           nvarchar(300) NULL,
    TaxNumber         nvarchar(30)  NULL,
    IsActive          bit           NOT NULL CONSTRAINT DF_Parties_IsActive DEFAULT (1),
    CreatedAt         datetime2     NOT NULL CONSTRAINT DF_Parties_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedBy         int           NULL,
    RowVer            rowversion    NOT NULL,
    CONSTRAINT CK_Parties_PartyKind CHECK (PartyKind IN (1, 2))
);
GO

CREATE TABLE core.DocumentTypes
(
    Id             int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_DocumentTypes PRIMARY KEY,
    NameAr         nvarchar(80) NOT NULL,
    RequiresExpiry bit          NOT NULL CONSTRAINT DF_DocumentTypes_RequiresExpiry DEFAULT (0)
);
GO

CREATE TABLE core.TaxRates
(
    Id          int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_TaxRates PRIMARY KEY,
    Code        nvarchar(10)  NOT NULL,
    NameAr      nvarchar(50)  NOT NULL,
    RatePercent decimal(5,2)  NOT NULL,
    IsActive    bit           NOT NULL CONSTRAINT DF_TaxRates_IsActive DEFAULT (1)
);
GO

CREATE TABLE core.Documents
(
    Id             int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Documents PRIMARY KEY,
    PartyId        int           NULL,
    AssetId        int           NULL,
    ExpenseId      int           NULL,
    ContractId     int           NULL,
    DocumentTypeId int           NOT NULL,
    Title          nvarchar(200) NOT NULL,
    StoragePath    nvarchar(400) NOT NULL,
    ContentType    nvarchar(100) NULL,
    SizeBytes      bigint        NULL,
    Sha256         binary(32)    NULL,
    IssuedOn       date          NULL,
    ExpiresOn      date          NULL,
    Notes          nvarchar(500) NULL,
    UploadedAt     datetime2     NOT NULL CONSTRAINT DF_Documents_UploadedAt DEFAULT (SYSUTCDATETIME()),
    UploadedBy     int           NULL
);
GO
