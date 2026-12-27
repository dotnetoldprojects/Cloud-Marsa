-- ============================================================
-- V004: hr schema (Hr module)
-- ============================================================

CREATE TABLE hr.Jobs
(
    Id     int          IDENTITY(1,1) NOT NULL CONSTRAINT PK_Jobs PRIMARY KEY,
    NameAr nvarchar(80) NOT NULL
);
GO

CREATE TABLE hr.Employees
(
    Id             int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Employees PRIMARY KEY,
    PartyId        int           NOT NULL,
    JobId          int           NOT NULL,
    DepartmentId   int           NULL,
    HireDate       date          NULL,
    TerminationDate date         NULL,
    BaseSalary     decimal(18,2) NOT NULL CONSTRAINT DF_Employees_BaseSalary DEFAULT (0),
    Housing        decimal(18,2) NOT NULL CONSTRAINT DF_Employees_Housing DEFAULT (0),
    Transportation decimal(18,2) NOT NULL CONSTRAINT DF_Employees_Transportation DEFAULT (0),
    TotalSalary    AS (CONVERT(decimal(18,2), BaseSalary + Housing + Transportation)) PERSISTED
);
GO
