-- ============================================================
-- V003: sec schema (Identity module)
-- ============================================================

CREATE TABLE sec.Users
(
    Id                 int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    EmployeeId         int           NOT NULL,
    UserName           nvarchar(50)  NOT NULL,
    PasswordHash       nvarchar(255) NOT NULL,
    IsActive           bit           NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    MustChangePassword bit           NOT NULL CONSTRAINT DF_Users_MustChangePassword DEFAULT (1),
    FailedLoginCount   int           NOT NULL CONSTRAINT DF_Users_FailedLoginCount DEFAULT (0),
    LockoutUntil       datetime2     NULL,
    LastLoginAt        datetime2     NULL,
    MaxDiscountPercent decimal(5,2)  NOT NULL CONSTRAINT DF_Users_MaxDiscountPercent DEFAULT (0)
);
GO

CREATE TABLE sec.Roles
(
    Id       int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
    Name     nvarchar(60) NOT NULL,
    IsSystem bit          NOT NULL CONSTRAINT DF_Roles_IsSystem DEFAULT (0)
);
GO

CREATE TABLE sec.Permissions
(
    Id     int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Permissions PRIMARY KEY,
    Code   nvarchar(100) NOT NULL,
    Module nvarchar(50)  NOT NULL,
    NameAr nvarchar(100) NOT NULL
);
GO

CREATE TABLE sec.RolePermissions
(
    RoleId       int NOT NULL,
    PermissionId int NOT NULL,
    CONSTRAINT PK_RolePermissions PRIMARY KEY (RoleId, PermissionId)
);
GO

CREATE TABLE sec.UserRoles
(
    UserId int NOT NULL,
    RoleId int NOT NULL,
    CONSTRAINT PK_UserRoles PRIMARY KEY (UserId, RoleId)
);
GO

CREATE TABLE sec.UserPermissionOverrides
(
    UserId       int  NOT NULL,
    PermissionId int  NOT NULL,
    IsGranted    bit  NOT NULL, -- 1 = grant, 0 = deny (deny wins)
    CONSTRAINT PK_UserPermissionOverrides PRIMARY KEY (UserId, PermissionId)
);
GO

CREATE TABLE sec.UserDepartments
(
    UserId       int NOT NULL,
    DepartmentId int NOT NULL,
    CONSTRAINT PK_UserDepartments PRIMARY KEY (UserId, DepartmentId)
);
GO

CREATE TABLE sec.AuditLog
(
    Id          bigint        IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLog PRIMARY KEY,
    OccurredAt  datetime2     NOT NULL CONSTRAINT DF_AuditLog_OccurredAt DEFAULT (SYSUTCDATETIME()),
    UserId      int           NULL,
    Action      tinyint       NOT NULL, -- 1 create, 2 update, 3 delete, 4 cancel/void, 5 approve, 6 login, 7 other
    EntityName  nvarchar(100) NOT NULL,
    EntityId    nvarchar(50)  NOT NULL,
    Summary     nvarchar(500) NULL,
    OldValues   nvarchar(max) NULL,
    NewValues   nvarchar(max) NULL,
    IpAddress   nvarchar(45)  NULL
);
GO
