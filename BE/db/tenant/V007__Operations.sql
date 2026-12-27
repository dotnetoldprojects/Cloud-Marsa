-- ============================================================
-- V007: ops schema (Fleet + Operations modules)
-- Foreign keys are added in V010.
-- ============================================================

CREATE TABLE ops.DriverTypes
(
    Id     int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_DriverTypes PRIMARY KEY,
    Code   nvarchar(20) NOT NULL, -- LOCAL / EXTERNAL
    NameAr nvarchar(50) NOT NULL
);
GO

CREATE TABLE ops.Drivers
(
    Id                int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_Drivers PRIMARY KEY,
    PartyId           int          NOT NULL,
    DriverTypeId      int          NOT NULL,
    EmployeeId        int          NULL, -- only for local drivers who are employees
    LicenseNo         nvarchar(50) NULL,
    LicenseExpiry     date         NULL,
    CommissionPercent decimal(5,2) NOT NULL CONSTRAINT DF_Drivers_CommissionPercent DEFAULT (0),
    IsActive          bit          NOT NULL CONSTRAINT DF_Drivers_IsActive DEFAULT (1)
);
GO

CREATE TABLE ops.DriverGuarantors
(
    Id               int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_DriverGuarantors PRIMARY KEY,
    DriverId         int          NOT NULL,
    GuarantorPartyId int          NOT NULL,
    Relationship     nvarchar(50) NULL
);
GO

CREATE TABLE ops.AssetOwners
(
    Id      int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_AssetOwners PRIMARY KEY,
    PartyId int           NOT NULL,
    Notes   nvarchar(500) NULL
);
GO

CREATE TABLE ops.AssetTypes
(
    Id                int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_AssetTypes PRIMARY KEY,
    DepartmentId      int          NOT NULL,
    Code              nvarchar(20) NOT NULL,
    NameAr            nvarchar(80) NOT NULL,
    NameEn            nvarchar(80) NULL,
    DefaultCapacity   smallint     NULL,
    RequiresDriver    bit          NOT NULL CONSTRAINT DF_AssetTypes_RequiresDriver DEFAULT (1),
    AllowsCompanions  bit          NOT NULL CONSTRAINT DF_AssetTypes_AllowsCompanions DEFAULT (0),
    IsActive          bit          NOT NULL CONSTRAINT DF_AssetTypes_IsActive DEFAULT (1)
);
GO

CREATE TABLE ops.Assets
(
    Id               int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Assets PRIMARY KEY,
    AssetTypeId      int           NOT NULL,
    Name             nvarchar(80)  NOT NULL,
    RegistrationNo   nvarchar(50)  NULL,
    ReferenceNo      nvarchar(50)  NULL,
    LengthM          decimal(8,2)  NULL,
    WidthM           decimal(8,2)  NULL,
    HeightM          decimal(8,2)  NULL,
    Capacity         smallint      NULL,
    EngineType       nvarchar(50)  NULL,
    EngineNumber     nvarchar(50)  NULL,
    FuelPerHour      decimal(8,2)  NULL,
    LicenseIssuedOn  date          NULL,
    LicenseExpiresOn date          NULL,
    OperatingFrom    time          NULL,
    OperatingTo      time          NULL,
    DisplayOrder     int           NOT NULL CONSTRAINT DF_Assets_DisplayOrder DEFAULT (0),
    Status           tinyint       NOT NULL CONSTRAINT DF_Assets_Status DEFAULT (1), -- 1 active, 2 under maintenance, 3 retired
    IsOperated       bit           NOT NULL CONSTRAINT DF_Assets_IsOperated DEFAULT (1),
    CreatedAt        datetime2     NOT NULL CONSTRAINT DF_Assets_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedBy        int           NULL,
    RowVer           rowversion    NOT NULL,
    CONSTRAINT CK_Assets_Status CHECK (Status IN (1, 2, 3))
);
GO

CREATE TABLE ops.AssetOwnerships
(
    Id                int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_AssetOwnerships PRIMARY KEY,
    AssetId           int          NOT NULL,
    OwnerId           int          NOT NULL,
    SharePercent      decimal(5,2) NOT NULL CONSTRAINT DF_AssetOwnerships_SharePercent DEFAULT (100),
    ContractStartDate date         NULL,
    ContractEndDate   date         NULL,
    DelegationDate    date         NULL,
    IsActive          bit          NOT NULL CONSTRAINT DF_AssetOwnerships_IsActive DEFAULT (1)
);
GO

CREATE TABLE ops.AssetDrivers
(
    AssetId   int  NOT NULL,
    DriverId  int  NOT NULL,
    IsDefault bit  NOT NULL CONSTRAINT DF_AssetDrivers_IsDefault DEFAULT (0),
    CONSTRAINT PK_AssetDrivers PRIMARY KEY (AssetId, DriverId)
);
GO

CREATE TABLE ops.AssetMovements
(
    Id             int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_AssetMovements PRIMARY KEY,
    AssetId        int           NOT NULL,
    Direction      tinyint       NOT NULL, -- 1 = out of marina, 2 = back in
    MovedAt        datetime2     NOT NULL,
    CounterReading decimal(18,2) NULL,
    PersonName     nvarchar(150) NULL,
    Reason         nvarchar(250) NULL,
    RecordedBy     int           NULL,
    CONSTRAINT CK_AssetMovements_Direction CHECK (Direction IN (1, 2))
);
GO

CREATE TABLE ops.MaintenanceRecords
(
    Id          int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_MaintenanceRecords PRIMARY KEY,
    AssetId     int           NOT NULL,
    StartedOn   date          NOT NULL,
    CompletedOn date          NULL,
    Notes       nvarchar(500) NULL,
    CreatedBy   int           NULL
);
GO

CREATE TABLE ops.BookingSources
(
    Id       int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_BookingSources PRIMARY KEY,
    Code     nvarchar(20) NOT NULL,
    NameAr   nvarchar(80) NOT NULL,
    IsActive bit          NOT NULL CONSTRAINT DF_BookingSources_IsActive DEFAULT (1)
);
GO

CREATE TABLE ops.Bookings
(
    Id                 int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Bookings PRIMARY KEY,
    BookingNo          int           NOT NULL,
    SourceId           int           NOT NULL,
    ExternalRef        nvarchar(100) NULL,
    CustomerId         int           NULL,
    ContactName        nvarchar(150) NULL,
    ContactMobile      nvarchar(20)  NULL,
    AssetTypeId        int           NOT NULL,
    AssetId            int           NULL,
    DurationId         int           NOT NULL,
    RequestedStartAt   datetime2     NOT NULL,
    PartySize          smallint      NOT NULL CONSTRAINT DF_Bookings_PartySize DEFAULT (1),
    QuotedAmount       decimal(18,2) NULL,
    DepositRequired    decimal(18,2) NULL,
    Status             tinyint       NOT NULL CONSTRAINT DF_Bookings_Status DEFAULT (1),
    -- 1 pending, 2 confirmed, 3 checked in, 4 cancelled, 5 no show, 6 expired
    CancelledAt        datetime2     NULL,
    CancelledBy        int           NULL,
    CancelReason       nvarchar(250) NULL,
    Notes              nvarchar(500) NULL,
    RawPayload         nvarchar(max) NULL,
    CreatedAt          datetime2     NOT NULL CONSTRAINT DF_Bookings_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedBy          int           NULL,
    RowVer             rowversion    NOT NULL,
    CONSTRAINT CK_Bookings_Status CHECK (Status IN (1, 2, 3, 4, 5, 6)),
    CONSTRAINT CK_Bookings_PartySize CHECK (PartySize >= 1)
);
GO

CREATE TABLE ops.MooringContracts
(
    Id                   int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_MooringContracts PRIMARY KEY,
    ContractNo           nvarchar(30)  NOT NULL,
    AssetId              int           NOT NULL,
    OwnerId              int           NOT NULL,
    IsFormal             bit           NOT NULL CONSTRAINT DF_MooringContracts_IsFormal DEFAULT (1),
    BillingCycle         tinyint       NOT NULL CONSTRAINT DF_MooringContracts_BillingCycle DEFAULT (2),
    -- 1 daily, 2 monthly, 3 quarterly, 4 yearly, 5 one-time
    RateAmount           decimal(18,2) NOT NULL,
    AgreedTotal          decimal(18,2) NULL,
    StartDate            date          NOT NULL,
    EndDate              date          NULL,
    Status               tinyint       NOT NULL CONSTRAINT DF_MooringContracts_Status DEFAULT (1), -- 1 active, 2 suspended, 3 terminated
    TerminatedAt         date          NULL,
    TerminationReason    nvarchar(250) NULL,
    RenewedFromContractId int          NULL,
    Notes                nvarchar(500) NULL,
    CreatedAt            datetime2     NOT NULL CONSTRAINT DF_MooringContracts_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedBy            int           NULL,
    CONSTRAINT CK_MooringContracts_BillingCycle CHECK (BillingCycle IN (1, 2, 3, 4, 5)),
    CONSTRAINT CK_MooringContracts_Status CHECK (Status IN (1, 2, 3))
);
GO

CREATE TABLE ops.Tickets
(
    Id               int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Tickets PRIMARY KEY,
    TicketNo         int           NOT NULL,
    BookingId        int           NULL,
    InvoiceLineId    int           NOT NULL, -- main trip line; set after creating the line
    AssetId          int           NOT NULL,
    DriverId         int           NULL,
    CustomerId       int           NULL, -- null = walk-in
    DurationId       int           NULL,
    PlannedMinutes   int           NOT NULL,
    StartAt          datetime2     NOT NULL,
    PlannedEndAt     datetime2     NOT NULL,
    ActualEndAt      datetime2     NULL,
    Status           tinyint       NOT NULL CONSTRAINT DF_Tickets_Status DEFAULT (1), -- 1 issued, 2 in progress, 3 completed, 4 cancelled
    CancelledAt      datetime2     NULL,
    CancelledBy      int           NULL,
    CancelReason     nvarchar(250) NULL,
    Notes            nvarchar(500) NULL,
    CreatedAt        datetime2     NOT NULL CONSTRAINT DF_Tickets_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedBy        int           NULL,
    CONSTRAINT CK_Tickets_Status CHECK (Status IN (1, 2, 3, 4)),
    CONSTRAINT CK_Tickets_PlannedMinutes CHECK (PlannedMinutes > 0)
);
GO

CREATE TABLE ops.TicketCompanions
(
    Id            int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_TicketCompanions PRIMARY KEY,
    TicketId      int           NOT NULL,
    CustomerId    int           NOT NULL,
    InvoiceLineId int           NULL,
    CreatedAt     datetime2     NOT NULL CONSTRAINT DF_TicketCompanions_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedBy     int           NULL
);
GO

CREATE TABLE ops.Rentals
(
    Id            int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Rentals PRIMARY KEY,
    RentalNo      int           NOT NULL,
    InvoiceLineId int           NULL,
    AssetId       int           NOT NULL,
    DriverId      int           NULL,
    CustomerId    int           NOT NULL,
    DurationId    int           NULL,
    RentedAt      datetime2     NOT NULL,
    StartAt       datetime2     NOT NULL,
    PlannedEndAt  datetime2     NOT NULL,
    ActualEndAt   datetime2     NULL,
    Status        tinyint       NOT NULL CONSTRAINT DF_Rentals_Status DEFAULT (1), -- 1 reserved, 2 active, 3 completed, 4 cancelled
    Notes         nvarchar(500) NULL,
    CreatedAt     datetime2     NOT NULL CONSTRAINT DF_Rentals_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CreatedBy     int           NULL,
    CONSTRAINT CK_Rentals_Status CHECK (Status IN (1, 2, 3, 4))
);
GO
