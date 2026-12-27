-- ============================================================
-- V013: Base seed data (reference data shared by every tenant)
-- ============================================================

-- Departments
INSERT INTO core.Departments (Code, NameAr, NameEn) VALUES
    (N'BOATS',  N'القوارب',        N'Boats'),
    (N'JETSKI', N'الدباب البحري',  N'Jet Skis');
GO

-- Tax rates (ZATCA categories)
INSERT INTO core.TaxRates (Code, NameAr, RatePercent) VALUES
    (N'S', N'ضريبة القيمة المضافة القياسية', 15.00),
    (N'Z', N'ضريبة القيمة المضافة الصفرية',  0.00),
    (N'E', N'معفاة من الضريبة',              0.00);
GO

-- Document types
INSERT INTO core.DocumentTypes (NameAr, RequiresExpiry) VALUES
    (N'الهوية الوطنية', 1),
    (N'الإقامة', 1),
    (N'جواز السفر', 1),
    (N'رخصة القيادة', 1),
    (N'عقد الرسو', 1),
    (N'فاتورة مورد', 0),
    (N'مستند آخر', 0);
GO

-- Jobs
INSERT INTO hr.Jobs (NameAr) VALUES
    (N'مدير النظام'),
    (N'مشرف'),
    (N'كاشير'),
    (N'محاسب'),
    (N'موظف');
GO

-- Driver types
INSERT INTO ops.DriverTypes (Code, NameAr) VALUES
    (N'LOCAL',    N'سائق محلي'),
    (N'EXTERNAL', N'سائق خارجي');
GO

-- Roles
INSERT INTO sec.Roles (Name, IsSystem) VALUES
    (N'Admin',      1),
    (N'Supervisor', 1),
    (N'Cashier',    1),
    (N'Accountant', 1);
GO

-- Permissions catalog
INSERT INTO sec.Permissions (Code, Module, NameAr) VALUES
    (N'users.view',        N'Identity',    N'عرض المستخدمين'),
    (N'users.manage',      N'Identity',    N'إدارة المستخدمين'),
    (N'roles.manage',      N'Identity',    N'إدارة الأدوار والصلاحيات'),
    (N'audit.view',        N'Identity',    N'عرض سجل المراجعة'),
    (N'parties.view',      N'Platform',    N'عرض الأشخاص'),
    (N'parties.manage',    N'Platform',    N'إدارة الأشخاص'),
    (N'documents.view',    N'Platform',    N'عرض المستندات'),
    (N'documents.manage',  N'Platform',    N'إدارة المستندات'),
    (N'settings.manage',   N'Platform',    N'إدارة إعدادات الشركة'),
    (N'employees.view',    N'Hr',          N'عرض الموظفين'),
    (N'employees.manage',  N'Hr',          N'إدارة الموظفين'),
    (N'customers.view',    N'Crm',         N'عرض العملاء'),
    (N'customers.manage',  N'Crm',         N'إدارة العملاء'),
    (N'suppliers.view',    N'Procurement', N'عرض الموردين'),
    (N'suppliers.manage',  N'Procurement', N'إدارة الموردين'),
    (N'assets.view',       N'Fleet',       N'عرض الأصول'),
    (N'assets.manage',     N'Fleet',       N'إدارة الأصول'),
    (N'drivers.view',      N'Fleet',       N'عرض السائقين'),
    (N'drivers.manage',    N'Fleet',       N'إدارة السائقين'),
    (N'maintenance.manage',N'Fleet',       N'إدارة الصيانة والحركة'),
    (N'pricing.view',      N'Pricing',     N'عرض الأسعار'),
    (N'pricing.manage',    N'Pricing',     N'إدارة قوائم الأسعار والعمولات'),
    (N'discounts.apply',   N'Pricing',     N'تطبيق الخصومات'),
    (N'discounts.override',N'Pricing',     N'تجاوز حد الخصم'),
    (N'bookings.view',     N'Operations',  N'عرض الحجوزات'),
    (N'bookings.manage',   N'Operations',  N'إدارة الحجوزات'),
    (N'tickets.view',      N'Operations',  N'عرض التذاكر'),
    (N'tickets.create',    N'Operations',  N'إصدار التذاكر'),
    (N'tickets.cancel',    N'Operations',  N'إلغاء التذاكر'),
    (N'rentals.view',      N'Operations',  N'عرض الإيجارات'),
    (N'rentals.manage',    N'Operations',  N'إدارة الإيجارات'),
    (N'contracts.view',    N'Operations',  N'عرض عقود الرسو'),
    (N'contracts.manage',  N'Operations',  N'إدارة عقود الرسو'),
    (N'invoices.view',     N'Finance',     N'عرض الفواتير'),
    (N'invoices.create',   N'Finance',     N'إصدار الفواتير'),
    (N'invoices.void',     N'Finance',     N'إلغاء الفواتير'),
    (N'payments.view',     N'Finance',     N'عرض المدفوعات'),
    (N'payments.create',   N'Finance',     N'تحصيل المدفوعات'),
    (N'payments.refund',   N'Finance',     N'رد المدفوعات'),
    (N'expenses.view',     N'Finance',     N'عرض المصروفات'),
    (N'expenses.manage',   N'Finance',     N'إدارة واعتماد المصروفات'),
    (N'accounts.manage',   N'Finance',     N'إدارة الحسابات المالية'),
    (N'shifts.open',       N'Finance',     N'فتح وردية الكاشير'),
    (N'shifts.close',      N'Finance',     N'إغلاق وردية الكاشير'),
    (N'settlements.manage',N'Finance',     N'تسوية مزودي الدفع'),
    (N'payouts.manage',    N'Finance',     N'صرف مستحقات الملاك والعمولات'),
    (N'reports.view',      N'Reporting',   N'عرض التقارير');
GO

-- Admin gets every permission
INSERT INTO sec.RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id
FROM sec.Roles r
CROSS JOIN sec.Permissions p
WHERE r.Name = N'Admin';
GO

-- Payment methods
INSERT INTO fin.PaymentMethods (Code, NameAr, Kind, RequiresReference) VALUES
    (N'CASH',     N'نقدي',         1, 0),
    (N'CARD',     N'شبكة / بطاقة', 2, 0),
    (N'TRANSFER', N'تحويل بنكي',   3, 1),
    (N'TAMARA',   N'تمارا',        4, 1);
GO

-- Expense categories
INSERT INTO fin.ExpenseCategories (Code, NameAr) VALUES
    (N'OPERATING',   N'مصروفات تشغيلية'),
    (N'MAINTENANCE', N'صيانة وإصلاح'),
    (N'FUEL',        N'وقود'),
    (N'SALARIES',    N'رواتب وأجور'),
    (N'UTILITIES',   N'كهرباء ومياه'),
    (N'OTHER',       N'مصروفات أخرى');
GO

-- Booking sources
INSERT INTO ops.BookingSources (Code, NameAr) VALUES
    (N'PHONE',   N'هاتف'),
    (N'WEBSITE', N'الموقع الإلكتروني'),
    (N'APP',     N'التطبيق'),
    (N'PARTNER', N'شريك خارجي'),
    (N'WALKIN',  N'حضور مباشر');
GO

-- Durations
INSERT INTO pricing.Durations (Minutes, NameAr) VALUES
    (30,  N'نصف ساعة'),
    (60,  N'ساعة'),
    (90,  N'ساعة ونصف'),
    (120, N'ساعتان');
GO

-- Service categories
INSERT INTO pricing.ServiceCategories (NameAr) VALUES
    (N'إضافات'),
    (N'مرافقين'),
    (N'أخرى');
GO

-- Document sequences (gapless numbering)
INSERT INTO core.DocumentSequences (DocType, Prefix, NextValue) VALUES
    (N'BOOKING',          NULL,    1),
    (N'TICKET',           NULL,    1),
    (N'RENTAL',           NULL,    1),
    (N'INVOICE',          NULL,    1),
    (N'CREDIT_NOTE',      NULL,    1),
    (N'EXPENSE',          NULL,    1),
    (N'MOORING_CONTRACT', N'MC-',  1);
GO

-- Tenant settings singleton (company name/timezone are updated by the provisioner)
INSERT INTO core.TenantSettings (Id, CompanyNameAr, CompanyNameEn, CurrencyCode, TimeZoneId) VALUES
    (1, N'مرسى اللؤلؤة', N'Marsa Al-Lulua', 'SAR', N'Asia/Riyadh');
GO

-- Default cash account (treasury) and bank account placeholders
INSERT INTO fin.MoneyAccounts (AccountType, NameAr, CurrencyCode, OpeningBalance) VALUES
    (1, N'الخزنة الرئيسية', 'SAR', 0),
    (2, N'الحساب البنكي الرئيسي', 'SAR', 0);
GO
