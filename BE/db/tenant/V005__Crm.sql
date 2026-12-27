-- ============================================================
-- V005: crm schema
-- ============================================================

CREATE TABLE crm.Customers
(
    Id      int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
    PartyId int           NOT NULL,
    Notes   nvarchar(500) NULL
);
GO
