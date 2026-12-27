-- ============================================================
-- V010: Unique indexes, filtered indexes, FKs and CHECK constraints
-- ============================================================

-- ------------------------------------------------------------
-- Unique indexes
-- ------------------------------------------------------------
CREATE UNIQUE INDEX UX_Departments_Code ON core.Departments(Code);
GO
CREATE UNIQUE INDEX UX_Parties_NationalId ON core.Parties(NationalIdType, NationalId) WHERE NationalId IS NOT NULL;
GO
CREATE UNIQUE INDEX UX_TaxRates_Code ON core.TaxRates(Code);
GO
CREATE UNIQUE INDEX UX_Employees_PartyId ON hr.Employees(PartyId);
GO
CREATE UNIQUE INDEX UX_Customers_PartyId ON crm.Customers(PartyId);
GO
CREATE UNIQUE INDEX UX_Suppliers_PartyId ON [proc].Suppliers(PartyId);
GO
CREATE UNIQUE INDEX UX_Users_UserName ON sec.Users(UserName);
GO
CREATE UNIQUE INDEX UX_Users_EmployeeId ON sec.Users(EmployeeId);
GO
CREATE UNIQUE INDEX UX_Roles_Name ON sec.Roles(Name);
GO
CREATE UNIQUE INDEX UX_Permissions_Code ON sec.Permissions(Code);
GO
CREATE UNIQUE INDEX UX_DriverTypes_Code ON ops.DriverTypes(Code);
GO
CREATE UNIQUE INDEX UX_Drivers_PartyId ON ops.Drivers(PartyId);
GO
CREATE UNIQUE INDEX UX_AssetOwners_PartyId ON ops.AssetOwners(PartyId);
GO
CREATE UNIQUE INDEX UX_AssetTypes_Code ON ops.AssetTypes(Code);
GO
CREATE UNIQUE INDEX UX_AssetOwnerships ON ops.AssetOwnerships(AssetId, OwnerId, ContractStartDate);
GO
CREATE UNIQUE INDEX UX_BookingSources_Code ON ops.BookingSources(Code);
GO
CREATE UNIQUE INDEX UX_Bookings_BookingNo ON ops.Bookings(BookingNo);
GO
CREATE UNIQUE INDEX UX_Bookings_Source_ExternalRef ON ops.Bookings(SourceId, ExternalRef) WHERE ExternalRef IS NOT NULL;
GO
CREATE UNIQUE INDEX UX_MooringContracts_ContractNo ON ops.MooringContracts(ContractNo);
GO
CREATE UNIQUE INDEX UX_Tickets_TicketNo ON ops.Tickets(TicketNo);
GO
CREATE UNIQUE INDEX UX_Tickets_InvoiceLineId ON ops.Tickets(InvoiceLineId);
GO
CREATE UNIQUE INDEX UX_TicketCompanions ON ops.TicketCompanions(TicketId, CustomerId);
GO
CREATE UNIQUE INDEX UX_Rentals_RentalNo ON ops.Rentals(RentalNo);
GO
CREATE UNIQUE INDEX UX_Rentals_InvoiceLine ON ops.Rentals(InvoiceLineId) WHERE InvoiceLineId IS NOT NULL;
GO
CREATE UNIQUE INDEX UX_Durations_Minutes ON pricing.Durations(Minutes);
GO
CREATE UNIQUE INDEX UX_PriceListItems ON pricing.PriceListItems(AssetTypeId, AssetId, DurationId, EffectiveFrom);
GO
CREATE UNIQUE INDEX UX_ServiceItemPrices ON pricing.ServiceItemPrices(ServiceItemId, DurationId, EffectiveFrom);
GO
CREATE UNIQUE INDEX UX_PaymentMethods_Code ON fin.PaymentMethods(Code);
GO
CREATE UNIQUE INDEX UX_Invoices_InvoiceNo ON fin.Invoices(InvoiceNo);
GO
CREATE UNIQUE INDEX UX_Expenses_ExpenseNo ON fin.Expenses(ExpenseNo);
GO
CREATE UNIQUE INDEX UX_Expenses_SupplierInvoice ON fin.Expenses(SupplierId, SupplierInvoiceNo) WHERE SupplierInvoiceNo IS NOT NULL;
GO
CREATE UNIQUE INDEX UX_ExpenseCategories_Code ON fin.ExpenseCategories(Code);
GO

-- ------------------------------------------------------------
-- Non-unique indexes (from DBML + review additions)
-- ------------------------------------------------------------
CREATE INDEX IX_Parties_Mobile ON core.Parties(Mobile);
GO
CREATE INDEX IX_Documents_Party ON core.Documents(PartyId);
GO
CREATE INDEX IX_Documents_Asset ON core.Documents(AssetId);
GO
CREATE INDEX IX_Documents_Expense ON core.Documents(ExpenseId);
GO
CREATE INDEX IX_Documents_Contract ON core.Documents(ContractId);
GO
CREATE INDEX IX_Documents_DocumentType ON core.Documents(DocumentTypeId);
GO
CREATE INDEX IX_Documents_Expiry ON core.Documents(ExpiresOn);
GO
CREATE INDEX IX_AuditLog_Entity ON sec.AuditLog(EntityName, EntityId);
GO
CREATE INDEX IX_AuditLog_User_Time ON sec.AuditLog(UserId, OccurredAt);
GO
CREATE INDEX IX_AuditLog_Time ON sec.AuditLog(OccurredAt);
GO
CREATE INDEX IX_UserDepartments_Department ON sec.UserDepartments(DepartmentId);
GO
CREATE INDEX IX_Employees_Job ON hr.Employees(JobId);
GO
CREATE INDEX IX_Employees_Department ON hr.Employees(DepartmentId);
GO
CREATE INDEX IX_Drivers_DriverType ON ops.Drivers(DriverTypeId);
GO
CREATE INDEX IX_Drivers_Employee ON ops.Drivers(EmployeeId);
GO
CREATE INDEX IX_DriverGuarantors_Driver ON ops.DriverGuarantors(DriverId);
GO
CREATE INDEX IX_DriverGuarantors_Party ON ops.DriverGuarantors(GuarantorPartyId);
GO
CREATE INDEX IX_AssetTypes_Department ON ops.AssetTypes(DepartmentId);
GO
CREATE INDEX IX_Assets_RegistrationNo ON ops.Assets(RegistrationNo);
GO
CREATE INDEX IX_Assets_Type ON ops.Assets(AssetTypeId);
GO
CREATE INDEX IX_AssetOwnerships_Owner ON ops.AssetOwnerships(OwnerId);
GO
CREATE INDEX IX_AssetDrivers_Driver ON ops.AssetDrivers(DriverId);
GO
CREATE INDEX IX_AssetMovements_Asset_Time ON ops.AssetMovements(AssetId, MovedAt);
GO
CREATE INDEX IX_Maintenance_Asset ON ops.MaintenanceRecords(AssetId);
GO
CREATE INDEX IX_Bookings_Status_Start ON ops.Bookings(Status, RequestedStartAt);
GO
CREATE INDEX IX_Bookings_Type_Start ON ops.Bookings(AssetTypeId, RequestedStartAt);
GO
CREATE INDEX IX_Bookings_Customer ON ops.Bookings(CustomerId);
GO
CREATE INDEX IX_MooringContracts_Asset_Start ON ops.MooringContracts(AssetId, StartDate);
GO
CREATE INDEX IX_MooringContracts_Owner ON ops.MooringContracts(OwnerId);
GO
CREATE INDEX IX_MooringContracts_Status ON ops.MooringContracts(Status);
GO
CREATE INDEX IX_MooringContracts_EndDate ON ops.MooringContracts(EndDate);
GO
CREATE INDEX IX_Tickets_Booking ON ops.Tickets(BookingId);
GO
CREATE INDEX IX_Tickets_Asset_Start ON ops.Tickets(AssetId, StartAt);
GO
CREATE INDEX IX_Tickets_Driver ON ops.Tickets(DriverId);
GO
CREATE INDEX IX_Tickets_Customer ON ops.Tickets(CustomerId);
GO
CREATE INDEX IX_Tickets_Status ON ops.Tickets(Status);
GO
CREATE INDEX IX_Rentals_Asset_Start ON ops.Rentals(AssetId, StartAt);
GO
CREATE INDEX IX_Rentals_Customer ON ops.Rentals(CustomerId);
GO
CREATE INDEX IX_Rentals_Status ON ops.Rentals(Status);
GO
CREATE INDEX IX_PriceListItems_Asset_Duration ON pricing.PriceListItems(AssetId, DurationId);
GO
CREATE INDEX IX_CommissionRules_AssetType ON pricing.CommissionRules(AssetTypeId);
GO
CREATE INDEX IX_CommissionRules_Asset ON pricing.CommissionRules(AssetId);
GO
CREATE INDEX IX_RevenueShareRules_AssetType ON pricing.RevenueShareRules(AssetTypeId);
GO
CREATE INDEX IX_RevenueShareRules_Asset ON pricing.RevenueShareRules(AssetId);
GO
CREATE INDEX IX_ServiceItems_Category ON pricing.ServiceItems(CategoryId);
GO
CREATE INDEX IX_ServiceItems_Department ON pricing.ServiceItems(DepartmentId);
GO
CREATE INDEX IX_DiscountPrograms_Customer ON pricing.DiscountPrograms(CustomerId);
GO
CREATE INDEX IX_DiscountPrograms_Department ON pricing.DiscountPrograms(DepartmentId);
GO
CREATE INDEX IX_CashierShifts_User ON fin.CashierShifts(UserId, StartedAt);
GO
CREATE INDEX IX_CashierShifts_Account ON fin.CashierShifts(MoneyAccountId);
GO
CREATE INDEX IX_Invoices_Dept_Date ON fin.Invoices(DepartmentId, IssuedAt);
GO
CREATE INDEX IX_Invoices_Customer ON fin.Invoices(CustomerId);
GO
CREATE INDEX IX_Invoices_MooringContract ON fin.Invoices(MooringContractId);
GO
CREATE INDEX IX_InvoiceLines_Invoice ON fin.InvoiceLines(InvoiceId);
GO
CREATE INDEX IX_InvoiceLines_SourceLine ON fin.InvoiceLines(SourceLineId);
GO
CREATE INDEX IX_InvoiceLines_Ticket ON fin.InvoiceLines(TicketId);
GO
CREATE INDEX IX_InvoiceLines_Rental ON fin.InvoiceLines(RentalId);
GO
CREATE INDEX IX_Payments_Invoice ON fin.Payments(InvoiceId);
GO
CREATE INDEX IX_Payments_Booking ON fin.Payments(BookingId);
GO
CREATE INDEX IX_Payments_Method_Ref ON fin.Payments(PaymentMethodId, ReferenceNo);
GO
CREATE INDEX IX_Payments_PaidAt ON fin.Payments(PaidAt);
GO
CREATE INDEX IX_Payments_Shift ON fin.Payments(ShiftId);
GO
CREATE INDEX IX_Payments_Account ON fin.Payments(MoneyAccountId);
GO
CREATE INDEX IX_MoneyTx_Account_Date ON fin.MoneyTransactions(MoneyAccountId, OccurredAt);
GO
CREATE INDEX IX_MoneyTx_Payment ON fin.MoneyTransactions(PaymentId);
GO
CREATE INDEX IX_MoneyTx_ExpensePayment ON fin.MoneyTransactions(ExpensePaymentId);
GO
CREATE INDEX IX_MoneyTx_OccurredAt ON fin.MoneyTransactions(OccurredAt);
GO
CREATE INDEX IX_CommissionLedger_Line ON fin.CommissionLedger(InvoiceLineId);
GO
CREATE INDEX IX_CommissionLedger_Driver ON fin.CommissionLedger(DriverId);
GO
CREATE INDEX IX_CommissionLedger_User ON fin.CommissionLedger(UserId);
GO
CREATE INDEX IX_RevenueShareLedger_Line ON fin.RevenueShareLedger(InvoiceLineId);
GO
CREATE INDEX IX_RevenueShareLedger_Owner ON fin.RevenueShareLedger(OwnerId);
GO
CREATE INDEX IX_ExpenseCategories_Parent ON fin.ExpenseCategories(ParentId);
GO
CREATE INDEX IX_Expenses_Date ON fin.Expenses(ExpenseDate);
GO
CREATE INDEX IX_Expenses_Dept_Date ON fin.Expenses(DepartmentId, ExpenseDate);
GO
CREATE INDEX IX_Expenses_Asset ON fin.Expenses(AssetId);
GO
CREATE INDEX IX_Expenses_Maintenance ON fin.Expenses(MaintenanceId);
GO
CREATE INDEX IX_Expenses_Supplier ON fin.Expenses(SupplierId);
GO
CREATE INDEX IX_ExpensePayments_Expense ON fin.ExpensePayments(ExpenseId);
GO
CREATE INDEX IX_ExpensePayments_Shift ON fin.ExpensePayments(ShiftId);
GO
CREATE INDEX IX_ExpensePayments_Account ON fin.ExpensePayments(MoneyAccountId);
GO
CREATE INDEX IX_ProviderSettlements_Method_Date ON fin.ProviderSettlements(PaymentMethodId, SettledOn);
GO

-- ------------------------------------------------------------
-- Foreign keys
-- ------------------------------------------------------------
ALTER TABLE core.Documents ADD CONSTRAINT FK_Documents_Parties FOREIGN KEY (PartyId) REFERENCES core.Parties(Id);
ALTER TABLE core.Documents ADD CONSTRAINT FK_Documents_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE core.Documents ADD CONSTRAINT FK_Documents_Expenses FOREIGN KEY (ExpenseId) REFERENCES fin.Expenses(Id);
ALTER TABLE core.Documents ADD CONSTRAINT FK_Documents_MooringContracts FOREIGN KEY (ContractId) REFERENCES ops.MooringContracts(Id);
ALTER TABLE core.Documents ADD CONSTRAINT FK_Documents_DocumentTypes FOREIGN KEY (DocumentTypeId) REFERENCES core.DocumentTypes(Id);
ALTER TABLE core.Documents ADD CONSTRAINT FK_Documents_Users FOREIGN KEY (UploadedBy) REFERENCES sec.Users(Id);
GO

ALTER TABLE hr.Employees ADD CONSTRAINT FK_Employees_Parties FOREIGN KEY (PartyId) REFERENCES core.Parties(Id);
ALTER TABLE hr.Employees ADD CONSTRAINT FK_Employees_Jobs FOREIGN KEY (JobId) REFERENCES hr.Jobs(Id);
ALTER TABLE hr.Employees ADD CONSTRAINT FK_Employees_Departments FOREIGN KEY (DepartmentId) REFERENCES core.Departments(Id);
GO

ALTER TABLE crm.Customers ADD CONSTRAINT FK_Customers_Parties FOREIGN KEY (PartyId) REFERENCES core.Parties(Id);
GO
ALTER TABLE [proc].Suppliers ADD CONSTRAINT FK_Suppliers_Parties FOREIGN KEY (PartyId) REFERENCES core.Parties(Id);
GO

ALTER TABLE sec.Users ADD CONSTRAINT FK_Users_Employees FOREIGN KEY (EmployeeId) REFERENCES hr.Employees(Id);
ALTER TABLE sec.RolePermissions ADD CONSTRAINT FK_RolePermissions_Roles FOREIGN KEY (RoleId) REFERENCES sec.Roles(Id);
ALTER TABLE sec.RolePermissions ADD CONSTRAINT FK_RolePermissions_Permissions FOREIGN KEY (PermissionId) REFERENCES sec.Permissions(Id);
ALTER TABLE sec.UserRoles ADD CONSTRAINT FK_UserRoles_Users FOREIGN KEY (UserId) REFERENCES sec.Users(Id);
ALTER TABLE sec.UserRoles ADD CONSTRAINT FK_UserRoles_Roles FOREIGN KEY (RoleId) REFERENCES sec.Roles(Id);
ALTER TABLE sec.UserPermissionOverrides ADD CONSTRAINT FK_UserPermissionOverrides_Users FOREIGN KEY (UserId) REFERENCES sec.Users(Id);
ALTER TABLE sec.UserPermissionOverrides ADD CONSTRAINT FK_UserPermissionOverrides_Permissions FOREIGN KEY (PermissionId) REFERENCES sec.Permissions(Id);
ALTER TABLE sec.UserDepartments ADD CONSTRAINT FK_UserDepartments_Users FOREIGN KEY (UserId) REFERENCES sec.Users(Id);
ALTER TABLE sec.UserDepartments ADD CONSTRAINT FK_UserDepartments_Departments FOREIGN KEY (DepartmentId) REFERENCES core.Departments(Id);
ALTER TABLE sec.AuditLog ADD CONSTRAINT FK_AuditLog_Users FOREIGN KEY (UserId) REFERENCES sec.Users(Id);
GO

ALTER TABLE ops.Drivers ADD CONSTRAINT FK_Drivers_Parties FOREIGN KEY (PartyId) REFERENCES core.Parties(Id);
ALTER TABLE ops.Drivers ADD CONSTRAINT FK_Drivers_DriverTypes FOREIGN KEY (DriverTypeId) REFERENCES ops.DriverTypes(Id);
ALTER TABLE ops.Drivers ADD CONSTRAINT FK_Drivers_Employees FOREIGN KEY (EmployeeId) REFERENCES hr.Employees(Id);
ALTER TABLE ops.DriverGuarantors ADD CONSTRAINT FK_DriverGuarantors_Drivers FOREIGN KEY (DriverId) REFERENCES ops.Drivers(Id);
ALTER TABLE ops.DriverGuarantors ADD CONSTRAINT FK_DriverGuarantors_Parties FOREIGN KEY (GuarantorPartyId) REFERENCES core.Parties(Id);
ALTER TABLE ops.AssetOwners ADD CONSTRAINT FK_AssetOwners_Parties FOREIGN KEY (PartyId) REFERENCES core.Parties(Id);
ALTER TABLE ops.AssetTypes ADD CONSTRAINT FK_AssetTypes_Departments FOREIGN KEY (DepartmentId) REFERENCES core.Departments(Id);
ALTER TABLE ops.Assets ADD CONSTRAINT FK_Assets_AssetTypes FOREIGN KEY (AssetTypeId) REFERENCES ops.AssetTypes(Id);
ALTER TABLE ops.Assets ADD CONSTRAINT FK_Assets_Users FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
ALTER TABLE ops.AssetOwnerships ADD CONSTRAINT FK_AssetOwnerships_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE ops.AssetOwnerships ADD CONSTRAINT FK_AssetOwnerships_AssetOwners FOREIGN KEY (OwnerId) REFERENCES ops.AssetOwners(Id);
ALTER TABLE ops.AssetDrivers ADD CONSTRAINT FK_AssetDrivers_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE ops.AssetDrivers ADD CONSTRAINT FK_AssetDrivers_Drivers FOREIGN KEY (DriverId) REFERENCES ops.Drivers(Id);
ALTER TABLE ops.AssetMovements ADD CONSTRAINT FK_AssetMovements_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE ops.AssetMovements ADD CONSTRAINT FK_AssetMovements_Users FOREIGN KEY (RecordedBy) REFERENCES sec.Users(Id);
ALTER TABLE ops.MaintenanceRecords ADD CONSTRAINT FK_MaintenanceRecords_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE ops.MaintenanceRecords ADD CONSTRAINT FK_MaintenanceRecords_Users FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
GO

ALTER TABLE ops.Bookings ADD CONSTRAINT FK_Bookings_BookingSources FOREIGN KEY (SourceId) REFERENCES ops.BookingSources(Id);
ALTER TABLE ops.Bookings ADD CONSTRAINT FK_Bookings_Customers FOREIGN KEY (CustomerId) REFERENCES crm.Customers(Id);
ALTER TABLE ops.Bookings ADD CONSTRAINT FK_Bookings_AssetTypes FOREIGN KEY (AssetTypeId) REFERENCES ops.AssetTypes(Id);
ALTER TABLE ops.Bookings ADD CONSTRAINT FK_Bookings_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE ops.Bookings ADD CONSTRAINT FK_Bookings_Durations FOREIGN KEY (DurationId) REFERENCES pricing.Durations(Id);
ALTER TABLE ops.Bookings ADD CONSTRAINT FK_Bookings_Users_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
ALTER TABLE ops.Bookings ADD CONSTRAINT FK_Bookings_Users_CancelledBy FOREIGN KEY (CancelledBy) REFERENCES sec.Users(Id);
GO

ALTER TABLE ops.MooringContracts ADD CONSTRAINT FK_MooringContracts_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE ops.MooringContracts ADD CONSTRAINT FK_MooringContracts_AssetOwners FOREIGN KEY (OwnerId) REFERENCES ops.AssetOwners(Id);
ALTER TABLE ops.MooringContracts ADD CONSTRAINT FK_MooringContracts_RenewedFrom FOREIGN KEY (RenewedFromContractId) REFERENCES ops.MooringContracts(Id);
ALTER TABLE ops.MooringContracts ADD CONSTRAINT FK_MooringContracts_Users FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
GO

ALTER TABLE ops.Tickets ADD CONSTRAINT FK_Tickets_Bookings FOREIGN KEY (BookingId) REFERENCES ops.Bookings(Id);
ALTER TABLE ops.Tickets ADD CONSTRAINT FK_Tickets_InvoiceLines FOREIGN KEY (InvoiceLineId) REFERENCES fin.InvoiceLines(Id);
ALTER TABLE ops.Tickets ADD CONSTRAINT FK_Tickets_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE ops.Tickets ADD CONSTRAINT FK_Tickets_Drivers FOREIGN KEY (DriverId) REFERENCES ops.Drivers(Id);
ALTER TABLE ops.Tickets ADD CONSTRAINT FK_Tickets_Customers FOREIGN KEY (CustomerId) REFERENCES crm.Customers(Id);
ALTER TABLE ops.Tickets ADD CONSTRAINT FK_Tickets_Durations FOREIGN KEY (DurationId) REFERENCES pricing.Durations(Id);
ALTER TABLE ops.Tickets ADD CONSTRAINT FK_Tickets_Users_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
ALTER TABLE ops.Tickets ADD CONSTRAINT FK_Tickets_Users_CancelledBy FOREIGN KEY (CancelledBy) REFERENCES sec.Users(Id);
GO

ALTER TABLE ops.TicketCompanions ADD CONSTRAINT FK_TicketCompanions_Tickets FOREIGN KEY (TicketId) REFERENCES ops.Tickets(Id);
ALTER TABLE ops.TicketCompanions ADD CONSTRAINT FK_TicketCompanions_Customers FOREIGN KEY (CustomerId) REFERENCES crm.Customers(Id);
ALTER TABLE ops.TicketCompanions ADD CONSTRAINT FK_TicketCompanions_InvoiceLines FOREIGN KEY (InvoiceLineId) REFERENCES fin.InvoiceLines(Id);
ALTER TABLE ops.TicketCompanions ADD CONSTRAINT FK_TicketCompanions_Users FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
GO

ALTER TABLE ops.Rentals ADD CONSTRAINT FK_Rentals_InvoiceLines FOREIGN KEY (InvoiceLineId) REFERENCES fin.InvoiceLines(Id);
ALTER TABLE ops.Rentals ADD CONSTRAINT FK_Rentals_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE ops.Rentals ADD CONSTRAINT FK_Rentals_Drivers FOREIGN KEY (DriverId) REFERENCES ops.Drivers(Id);
ALTER TABLE ops.Rentals ADD CONSTRAINT FK_Rentals_Customers FOREIGN KEY (CustomerId) REFERENCES crm.Customers(Id);
ALTER TABLE ops.Rentals ADD CONSTRAINT FK_Rentals_Durations FOREIGN KEY (DurationId) REFERENCES pricing.Durations(Id);
ALTER TABLE ops.Rentals ADD CONSTRAINT FK_Rentals_Users FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
GO

ALTER TABLE pricing.PriceListItems ADD CONSTRAINT FK_PriceListItems_AssetTypes FOREIGN KEY (AssetTypeId) REFERENCES ops.AssetTypes(Id);
ALTER TABLE pricing.PriceListItems ADD CONSTRAINT FK_PriceListItems_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE pricing.PriceListItems ADD CONSTRAINT FK_PriceListItems_Durations FOREIGN KEY (DurationId) REFERENCES pricing.Durations(Id);
ALTER TABLE pricing.PriceListItems ADD CONSTRAINT FK_PriceListItems_Users FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
ALTER TABLE pricing.CommissionRules ADD CONSTRAINT FK_CommissionRules_AssetTypes FOREIGN KEY (AssetTypeId) REFERENCES ops.AssetTypes(Id);
ALTER TABLE pricing.CommissionRules ADD CONSTRAINT FK_CommissionRules_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE pricing.CommissionRules ADD CONSTRAINT FK_CommissionRules_Durations FOREIGN KEY (DurationId) REFERENCES pricing.Durations(Id);
ALTER TABLE pricing.RevenueShareRules ADD CONSTRAINT FK_RevenueShareRules_AssetTypes FOREIGN KEY (AssetTypeId) REFERENCES ops.AssetTypes(Id);
ALTER TABLE pricing.RevenueShareRules ADD CONSTRAINT FK_RevenueShareRules_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE pricing.ServiceItems ADD CONSTRAINT FK_ServiceItems_ServiceCategories FOREIGN KEY (CategoryId) REFERENCES pricing.ServiceCategories(Id);
ALTER TABLE pricing.ServiceItems ADD CONSTRAINT FK_ServiceItems_Departments FOREIGN KEY (DepartmentId) REFERENCES core.Departments(Id);
ALTER TABLE pricing.ServiceItems ADD CONSTRAINT FK_ServiceItems_TaxRates FOREIGN KEY (TaxRateId) REFERENCES core.TaxRates(Id);
ALTER TABLE pricing.ServiceItemPrices ADD CONSTRAINT FK_ServiceItemPrices_ServiceItems FOREIGN KEY (ServiceItemId) REFERENCES pricing.ServiceItems(Id);
ALTER TABLE pricing.ServiceItemPrices ADD CONSTRAINT FK_ServiceItemPrices_Durations FOREIGN KEY (DurationId) REFERENCES pricing.Durations(Id);
ALTER TABLE pricing.DiscountPrograms ADD CONSTRAINT FK_DiscountPrograms_Customers FOREIGN KEY (CustomerId) REFERENCES crm.Customers(Id);
ALTER TABLE pricing.DiscountPrograms ADD CONSTRAINT FK_DiscountPrograms_Departments FOREIGN KEY (DepartmentId) REFERENCES core.Departments(Id);
ALTER TABLE pricing.DiscountPrograms ADD CONSTRAINT FK_DiscountPrograms_Permissions FOREIGN KEY (RequiredPermissionId) REFERENCES sec.Permissions(Id);
GO

ALTER TABLE fin.MoneyAccounts ADD CONSTRAINT FK_MoneyAccounts_Departments FOREIGN KEY (DepartmentId) REFERENCES core.Departments(Id);
ALTER TABLE fin.MoneyAccounts ADD CONSTRAINT FK_MoneyAccounts_Users FOREIGN KEY (OwnerUserId) REFERENCES sec.Users(Id);
ALTER TABLE fin.CashierShifts ADD CONSTRAINT FK_CashierShifts_Users FOREIGN KEY (UserId) REFERENCES sec.Users(Id);
ALTER TABLE fin.CashierShifts ADD CONSTRAINT FK_CashierShifts_MoneyAccounts FOREIGN KEY (MoneyAccountId) REFERENCES fin.MoneyAccounts(Id);
GO

ALTER TABLE fin.Invoices ADD CONSTRAINT FK_Invoices_OriginalInvoice FOREIGN KEY (OriginalInvoiceId) REFERENCES fin.Invoices(Id);
ALTER TABLE fin.Invoices ADD CONSTRAINT FK_Invoices_MooringContracts FOREIGN KEY (MooringContractId) REFERENCES ops.MooringContracts(Id);
ALTER TABLE fin.Invoices ADD CONSTRAINT FK_Invoices_Departments FOREIGN KEY (DepartmentId) REFERENCES core.Departments(Id);
ALTER TABLE fin.Invoices ADD CONSTRAINT FK_Invoices_Customers FOREIGN KEY (CustomerId) REFERENCES crm.Customers(Id);
ALTER TABLE fin.Invoices ADD CONSTRAINT FK_Invoices_Users FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
GO

ALTER TABLE fin.InvoiceLines ADD CONSTRAINT FK_InvoiceLines_Invoices FOREIGN KEY (InvoiceId) REFERENCES fin.Invoices(Id);
ALTER TABLE fin.InvoiceLines ADD CONSTRAINT FK_InvoiceLines_SourceLine FOREIGN KEY (SourceLineId) REFERENCES fin.InvoiceLines(Id);
ALTER TABLE fin.InvoiceLines ADD CONSTRAINT FK_InvoiceLines_Tickets FOREIGN KEY (TicketId) REFERENCES ops.Tickets(Id);
ALTER TABLE fin.InvoiceLines ADD CONSTRAINT FK_InvoiceLines_Rentals FOREIGN KEY (RentalId) REFERENCES ops.Rentals(Id);
ALTER TABLE fin.InvoiceLines ADD CONSTRAINT FK_InvoiceLines_ServiceItems FOREIGN KEY (ServiceItemId) REFERENCES pricing.ServiceItems(Id);
ALTER TABLE fin.InvoiceLines ADD CONSTRAINT FK_InvoiceLines_PriceListItems FOREIGN KEY (PriceListItemId) REFERENCES pricing.PriceListItems(Id);
ALTER TABLE fin.InvoiceLines ADD CONSTRAINT FK_InvoiceLines_DiscountPrograms FOREIGN KEY (DiscountProgramId) REFERENCES pricing.DiscountPrograms(Id);
ALTER TABLE fin.InvoiceLines ADD CONSTRAINT FK_InvoiceLines_TaxRates FOREIGN KEY (TaxRateId) REFERENCES core.TaxRates(Id);
GO

ALTER TABLE fin.Payments ADD CONSTRAINT FK_Payments_Invoices FOREIGN KEY (InvoiceId) REFERENCES fin.Invoices(Id);
ALTER TABLE fin.Payments ADD CONSTRAINT FK_Payments_Bookings FOREIGN KEY (BookingId) REFERENCES ops.Bookings(Id);
ALTER TABLE fin.Payments ADD CONSTRAINT FK_Payments_PaymentMethods FOREIGN KEY (PaymentMethodId) REFERENCES fin.PaymentMethods(Id);
ALTER TABLE fin.Payments ADD CONSTRAINT FK_Payments_MoneyAccounts FOREIGN KEY (MoneyAccountId) REFERENCES fin.MoneyAccounts(Id);
ALTER TABLE fin.Payments ADD CONSTRAINT FK_Payments_CashierShifts FOREIGN KEY (ShiftId) REFERENCES fin.CashierShifts(Id);
ALTER TABLE fin.Payments ADD CONSTRAINT FK_Payments_Users FOREIGN KEY (ReceivedBy) REFERENCES sec.Users(Id);
GO

ALTER TABLE fin.MoneyTransactions ADD CONSTRAINT FK_MoneyTransactions_MoneyAccounts FOREIGN KEY (MoneyAccountId) REFERENCES fin.MoneyAccounts(Id);
ALTER TABLE fin.MoneyTransactions ADD CONSTRAINT FK_MoneyTransactions_Payments FOREIGN KEY (PaymentId) REFERENCES fin.Payments(Id);
ALTER TABLE fin.MoneyTransactions ADD CONSTRAINT FK_MoneyTransactions_ExpensePayments FOREIGN KEY (ExpensePaymentId) REFERENCES fin.ExpensePayments(Id);
ALTER TABLE fin.MoneyTransactions ADD CONSTRAINT FK_MoneyTransactions_Users FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
GO

ALTER TABLE fin.ProviderSettlements ADD CONSTRAINT FK_ProviderSettlements_PaymentMethods FOREIGN KEY (PaymentMethodId) REFERENCES fin.PaymentMethods(Id);
ALTER TABLE fin.ProviderSettlements ADD CONSTRAINT FK_ProviderSettlements_FromAccount FOREIGN KEY (FromAccountId) REFERENCES fin.MoneyAccounts(Id);
ALTER TABLE fin.ProviderSettlements ADD CONSTRAINT FK_ProviderSettlements_ToAccount FOREIGN KEY (ToBankAccountId) REFERENCES fin.MoneyAccounts(Id);
ALTER TABLE fin.SettlementPayments ADD CONSTRAINT FK_SettlementPayments_Settlements FOREIGN KEY (SettlementId) REFERENCES fin.ProviderSettlements(Id);
ALTER TABLE fin.SettlementPayments ADD CONSTRAINT FK_SettlementPayments_Payments FOREIGN KEY (PaymentId) REFERENCES fin.Payments(Id);
GO

ALTER TABLE fin.CommissionLedger ADD CONSTRAINT FK_CommissionLedger_InvoiceLines FOREIGN KEY (InvoiceLineId) REFERENCES fin.InvoiceLines(Id);
ALTER TABLE fin.CommissionLedger ADD CONSTRAINT FK_CommissionLedger_Users FOREIGN KEY (UserId) REFERENCES sec.Users(Id);
ALTER TABLE fin.CommissionLedger ADD CONSTRAINT FK_CommissionLedger_Drivers FOREIGN KEY (DriverId) REFERENCES ops.Drivers(Id);
ALTER TABLE fin.CommissionLedger ADD CONSTRAINT FK_CommissionLedger_CommissionRules FOREIGN KEY (RuleId) REFERENCES pricing.CommissionRules(Id);
ALTER TABLE fin.RevenueShareLedger ADD CONSTRAINT FK_RevenueShareLedger_InvoiceLines FOREIGN KEY (InvoiceLineId) REFERENCES fin.InvoiceLines(Id);
ALTER TABLE fin.RevenueShareLedger ADD CONSTRAINT FK_RevenueShareLedger_AssetOwners FOREIGN KEY (OwnerId) REFERENCES ops.AssetOwners(Id);
ALTER TABLE fin.RevenueShareLedger ADD CONSTRAINT FK_RevenueShareLedger_RevenueShareRules FOREIGN KEY (RuleId) REFERENCES pricing.RevenueShareRules(Id);
GO

ALTER TABLE fin.ExpenseCategories ADD CONSTRAINT FK_ExpenseCategories_Parent FOREIGN KEY (ParentId) REFERENCES fin.ExpenseCategories(Id);
ALTER TABLE fin.Expenses ADD CONSTRAINT FK_Expenses_ExpenseCategories FOREIGN KEY (CategoryId) REFERENCES fin.ExpenseCategories(Id);
ALTER TABLE fin.Expenses ADD CONSTRAINT FK_Expenses_Suppliers FOREIGN KEY (SupplierId) REFERENCES [proc].Suppliers(Id);
ALTER TABLE fin.Expenses ADD CONSTRAINT FK_Expenses_Departments FOREIGN KEY (DepartmentId) REFERENCES core.Departments(Id);
ALTER TABLE fin.Expenses ADD CONSTRAINT FK_Expenses_Assets FOREIGN KEY (AssetId) REFERENCES ops.Assets(Id);
ALTER TABLE fin.Expenses ADD CONSTRAINT FK_Expenses_MaintenanceRecords FOREIGN KEY (MaintenanceId) REFERENCES ops.MaintenanceRecords(Id);
ALTER TABLE fin.Expenses ADD CONSTRAINT FK_Expenses_TaxRates FOREIGN KEY (TaxRateId) REFERENCES core.TaxRates(Id);
ALTER TABLE fin.Expenses ADD CONSTRAINT FK_Expenses_Users_ApprovedBy FOREIGN KEY (ApprovedBy) REFERENCES sec.Users(Id);
ALTER TABLE fin.Expenses ADD CONSTRAINT FK_Expenses_Users_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES sec.Users(Id);
ALTER TABLE fin.ExpensePayments ADD CONSTRAINT FK_ExpensePayments_Expenses FOREIGN KEY (ExpenseId) REFERENCES fin.Expenses(Id);
ALTER TABLE fin.ExpensePayments ADD CONSTRAINT FK_ExpensePayments_PaymentMethods FOREIGN KEY (PaymentMethodId) REFERENCES fin.PaymentMethods(Id);
ALTER TABLE fin.ExpensePayments ADD CONSTRAINT FK_ExpensePayments_MoneyAccounts FOREIGN KEY (MoneyAccountId) REFERENCES fin.MoneyAccounts(Id);
ALTER TABLE fin.ExpensePayments ADD CONSTRAINT FK_ExpensePayments_CashierShifts FOREIGN KEY (ShiftId) REFERENCES fin.CashierShifts(Id);
ALTER TABLE fin.ExpensePayments ADD CONSTRAINT FK_ExpensePayments_Users FOREIGN KEY (PaidBy) REFERENCES sec.Users(Id);
GO

-- ------------------------------------------------------------
-- CHECK constraints
-- ------------------------------------------------------------
ALTER TABLE core.Documents ADD CONSTRAINT CK_Documents_SingleParent CHECK
(
    (CASE WHEN PartyId    IS NOT NULL THEN 1 ELSE 0 END +
     CASE WHEN AssetId    IS NOT NULL THEN 1 ELSE 0 END +
     CASE WHEN ExpenseId  IS NOT NULL THEN 1 ELSE 0 END +
     CASE WHEN ContractId IS NOT NULL THEN 1 ELSE 0 END) = 1
);
GO
ALTER TABLE core.TaxRates ADD CONSTRAINT CK_TaxRates_Rate CHECK (RatePercent >= 0 AND RatePercent <= 100);
GO
ALTER TABLE fin.Payments ADD CONSTRAINT CK_Payments_InvoiceOrBooking CHECK (InvoiceId IS NOT NULL OR BookingId IS NOT NULL);
GO
ALTER TABLE fin.MoneyTransactions ADD CONSTRAINT CK_MoneyTx_SingleSource CHECK
(
    (CASE WHEN PaymentId        IS NOT NULL THEN 1 ELSE 0 END +
     CASE WHEN ExpensePaymentId IS NOT NULL THEN 1 ELSE 0 END) <= 1
);
GO
ALTER TABLE ops.MooringContracts ADD CONSTRAINT CK_MooringContracts_FormalEndDate CHECK (IsFormal = 0 OR EndDate IS NOT NULL);
GO
ALTER TABLE ops.AssetOwnerships ADD CONSTRAINT CK_AssetOwnerships_Share CHECK (SharePercent >= 0 AND SharePercent <= 100);
GO
ALTER TABLE pricing.RevenueShareRules ADD CONSTRAINT CK_RevenueShareRules_MarinaShare CHECK (MarinaSharePercent >= 0 AND MarinaSharePercent <= 100);
GO
ALTER TABLE pricing.DiscountPrograms ADD CONSTRAINT CK_DiscountPrograms_Value CHECK (Value >= 0 AND (Method <> 1 OR Value <= 100));
GO
