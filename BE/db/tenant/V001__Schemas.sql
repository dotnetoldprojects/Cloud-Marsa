-- ============================================================
-- Marina ERP - Tenant database
-- V001: Schemas
-- ============================================================

IF SCHEMA_ID(N'core') IS NULL EXEC(N'CREATE SCHEMA [core]');
GO
IF SCHEMA_ID(N'sec') IS NULL EXEC(N'CREATE SCHEMA [sec]');
GO
IF SCHEMA_ID(N'hr') IS NULL EXEC(N'CREATE SCHEMA [hr]');
GO
IF SCHEMA_ID(N'crm') IS NULL EXEC(N'CREATE SCHEMA [crm]');
GO
IF SCHEMA_ID(N'proc') IS NULL EXEC(N'CREATE SCHEMA [proc]');
GO
IF SCHEMA_ID(N'ops') IS NULL EXEC(N'CREATE SCHEMA [ops]');
GO
IF SCHEMA_ID(N'pricing') IS NULL EXEC(N'CREATE SCHEMA [pricing]');
GO
IF SCHEMA_ID(N'fin') IS NULL EXEC(N'CREATE SCHEMA [fin]');
GO
