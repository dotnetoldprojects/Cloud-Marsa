-- ============================================================
-- V006: proc schema (Procurement module)
-- ============================================================

CREATE TABLE [proc].Suppliers
(
    Id               int           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Suppliers PRIMARY KEY,
    PartyId          int           NOT NULL,
    PaymentTermsDays smallint      NOT NULL CONSTRAINT DF_Suppliers_PaymentTermsDays DEFAULT (0),
    Notes            nvarchar(500) NULL,
    IsActive         bit           NOT NULL CONSTRAINT DF_Suppliers_IsActive DEFAULT (1)
);
GO
