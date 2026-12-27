# خطة مشروع Marina ERP التقنية
### Modular Monolith + Multi-Tenant + CQRS + UoW + Dapper (.NET REST API)

| | |
|---|---|
| الإصدار | 1.0 (مسودة للمراجعة) |
| التاريخ | 2026-12-22 |
| المرجع | مخطط قاعدة البيانات `marina_core.dbml` (v4.1، 55 جدول) |
| النطاق | الـ Backend (REST API) فقط |

---

## 1. الهدف والنطاق

**الهدف:** Backend واحد (Modular Monolith) لنظام ERP لمرسى بحري فيه قسمين: القوارب والدباب البحري.

**ضمن النطاق:** الأشخاص والموظفين والعملاء والسواقين والملاك، الصلاحيات، الأصول، التسعير، الحجز والتذاكر والإيجار وعقود الرسو، الفواتير والمدفوعات والخزن والبنوك والمصروفات، سجل المراجعة، التقارير.

**خارج النطاق (مراحل لاحقة أو جهات أخرى):**
- الـ Frontend (React أو Svelte، وTauri للطباعة).
- الفوترة الإلكترونية مع هيئة الزكاة والضريبة: بورتال العميل هو المسؤول، والنظام يسجل فقط.
- بوابة الملاك وشاشة المرسى الحية (مرحلة لاحقة بعد استقرار النواة).

**تعريف المستأجر (Tenant):** كل مرسى أو شركة = Tenant. الأقسام (BOATS/JETSKI) داخل المستأجر الواحد وليست مستأجرين (`core.Departments`).

---

## 2. القرارات المعمارية

| # | القرار | الاختيار | السبب | البديل المرفوض |
|---|---|---|---|---|
| D1 | شكل النظام | Modular Monolith | مطور واحد، نشر بسيط على سيرفرات العميل، حدود واضحة بين الموديولات | Microservices (تعقيد تشغيلي بلا فايدة هنا) |
| D2 | استراتيجية Multi-Tenant | **Database-per-Tenant** + قاعدة Catalog مشتركة | المخطط (55 جدول) مكتوب من غير `TenantId`، عزل كامل للبيانات، Backup وRestore لكل مستأجر، يناسب التشغيل على سيرفرات العميل | Shared DB مع `TenantId` في كل جدول (يغيّر السكيما كلها ويزوّد خطر تسريب البيانات) |
| D3 | الوصول للبيانات | Dapper + SQL صريح | تحكم كامل في الاستعلامات والـ Locks والتقارير | EF Core |
| D4 | CQRS | **خفيف**: فصل Commands عن Queries في نفس الداتابيز | يكفي المشروع، من غير Event Sourcing ولا قاعدة قراءة منفصلة | CQRS كامل بقواعد منفصلة (تعقيد زائد) |
| D5 | Unit of Work | Transaction واحدة لكل Command، يديرها Pipeline | ذرّية العمليات المالية (فاتورة + دفعة + دفتر عمولات) | Transaction داخل كل Handler يدويًا |
| D6 | الـ API | Minimal APIs، Endpoint لكل Use Case، مجموعات لكل موديول | أنسب لـ Vertical Slices | Controllers ضخمة |
| D7 | الـ Migrations | DbUp (سكريبتات SQL مرقمة) تتنفذ على كل Tenant | الاتساق مع Dapper وSQL الجاهز من الـ DBML | EF Migrations |
| D8 | الـ Mediator | Dispatcher بسيط مكتوب داخل المشروع | مفيش اعتماد على مكتبة خارجية (راجع ترخيص أي مكتبة قبل الاعتماد) | مكتبة Mediator خارجية |
| D9 | محرك الداتابيز | **SQL Server** (افتراضي، المخطط مكتوب بيه) | `rowversion` و`datetime2` و`nvarchar` موجودين في السكيما | PostgreSQL (قرار مفتوح، راجع القسم 15) |
| D10 | الفلوس | `decimal(18,2)` + سياسة تقريب صريحة | القسم 9 | `float` ممنوع تمامًا |

> **ملحوظة تنفيذية:** أول عميل هيشتغل على سيرفراته (On-Prem) بمستأجر واحد. لذلك: نبني **طبقات الـ Multi-Tenancy من اليوم الأول** (التعرف على المستأجر، مصنع الاتصال، الـ Catalog)، لكن **ما نبنيش** واجهة إدارة المستأجرين أو الفوترة والباقات إلا لما يظهر عميل تاني.

---

## 3. هيكل الـ Solution

```text
Marina.sln
├─ Directory.Build.props          # Nullable، TreatWarningsAsErrors، Analyzers
├─ Directory.Packages.props       # إدارة مركزية لإصدارات الحزم
├─ src/
│  ├─ Marina.Api/                 # Composition Root: Program.cs، Middleware، تسجيل الموديولات
│  ├─ BuildingBlocks/
│  │  ├─ Marina.SharedKernel/               # Result، Error، Entity، ValueObject، DomainEvent، IClock
│  │  ├─ Marina.Application.Abstractions/   # ICommand، IQuery، Handlers، IUnitOfWork، ITenantContext
│  │  └─ Marina.Infrastructure/             # Dapper helpers، UnitOfWork، DbConnectionFactory،
│  │                                        # Tenancy، Outbox، Serilog، Auth
│  └─ Modules/
│     ├─ Identity/     (Marina.Modules.Identity + .Contracts)
│     ├─ Platform/     (Marina.Modules.Platform + .Contracts)
│     ├─ Hr/  Crm/  Procurement/  Fleet/  Pricing/  Operations/  Finance/  Reporting/
├─ tests/
│  ├─ Marina.Architecture.Tests/
│  ├─ Marina.<Module>.UnitTests/
│  └─ Marina.IntegrationTests/
├─ db/
│  ├─ catalog/                    # سكريبتات قاعدة الـ Catalog
│  └─ tenant/                     # V001__core.sql, V002__hr.sql, ... (مقسمة بالموديول)
├─ docs/adr/                      # قرار معماري = ملف قصير
└─ docker/
```

**شكل الموديول الواحد:**

```text
Marina.Modules.Finance/
├─ Domain/           # Aggregates، Value Objects، Domain Services (InvoiceCalculator)
├─ Application/      # Commands، Queries، Handlers، Validators، DTOs
├─ Infrastructure/   # Repositories (Dapper)، ملفات SQL، تسجيل الـ DI
└─ Endpoints/        # Minimal API endpoint classes
Marina.Modules.Finance.Contracts/   # واجهات وأحداث وDTOs عامة فقط (اللي بيشوفها باقي الموديولات)
```

كل شيء داخل مشروع الموديول `internal`، والـ `Contracts` هو الواجهة العامة الوحيدة.

---

## 4. خريطة الموديولات

| الموديول | الجداول (Schema) | المسؤولية | يعتمد على (عبر Contracts) |
|---|---|---|---|
| **Identity** | `sec.*` (Users, Roles, Permissions, RolePermissions, UserRoles, UserPermissionOverrides, UserDepartments, AuditLog) | تسجيل الدخول، الصلاحيات، نطاق الأقسام، سجل المراجعة | Hr، Platform |
| **Platform** | `core.Departments, Parties, DocumentTypes, Documents, TaxRates` | هوية الأشخاص، الملفات، الضرائب، الأقسام | لا شيء |
| **Hr** | `hr.Jobs, Employees` | الوظائف والموظفين | Platform |
| **Crm** | `crm.Customers` | العملاء (ومنهم المرافقين) | Platform |
| **Procurement** | `proc.Suppliers` | الموردين | Platform |
| **Fleet** | `ops.AssetTypes, Assets, AssetOwners, AssetOwnerships, AssetDrivers, DriverTypes, Drivers, DriverGuarantors, AssetMovements, MaintenanceRecords` | الأصول والملاك والسواقين والحركة والصيانة | Platform، Hr |
| **Pricing** | `pricing.*` | المدد، قوائم الأسعار، العمولات، حصص الملاك، الخدمات، الخصومات | Fleet، Crm |
| **Operations** | `ops.BookingSources, Bookings, Tickets, TicketCompanions, Rentals, MooringContracts` | دورة التشغيل: حجز ثم تذكرة، إيجار، عقود الرسو | Fleet، Pricing، Crm، **Finance.Contracts** |
| **Finance** | `fin.*` (Invoices, InvoiceLines, Payments, MoneyAccounts, CashierShifts, MoneyTransactions, ProviderSettlements, SettlementPayments, CommissionLedger, RevenueShareLedger, Expense*, PaymentMethods) | الفواتير والدفع والخزن والتسويات والمصروفات | Platform (ضرائب)، Crm، Procurement |
| **Reporting** | Views عامة فقط | التقارير | قراءة عبر Views |

---

## 5. قواعد الحدود بين الموديولات

1. **الـ Foreign Keys بين الـ Schemas مسموحة في الداتابيز** (المخطط فيه كثير منها)، لكن **الكود** ممنوع يقرأ أو يكتب جداول موديول تاني مباشرة.
2. التواصل بين الموديولات بطريقتين فقط:
   - **استدعاء مباشر عبر واجهة في `Contracts`** (مثل `IPriceResolver` و`IBilling`).
   - **Integration Events عبر Outbox** للحاجات غير المتزامنة (إشعارات، مزامنة الحجوزات).
3. **التقارير**: كل موديول يعرّض **Views** (`ops.vw_...`) كعقد قراءة، والـ Reporting يستعلم منها فقط.
4. **الدائرة المعروفة:** `ops.Tickets.InvoiceLineId` يشاور على `fin.InvoiceLines`، و`fin.InvoiceLines.TicketId` يشاور على `ops.Tickets`. الحل:
   - **Operations يعتمد على `Finance.Contracts`** (مثل `IBilling.CreateInvoice(...)`)، و**Finance لا يعتمد على Operations**.
   - في Finance، أعمدة `TicketId` و`RentalId` مجرد أرقام (من غير تحميل كيانات Operations).
   - **عملية البيع (إصدار تذكرة) تتنسق داخل Handler في Operations**: يحسب السعر من Pricing، ثم ينشئ الفاتورة عبر Finance، ثم يسجل دفتر العمولات والحصص.
5. **اختبارات معمارية** (NetArchTest أو ArchUnitNET) تفشل البناء عند:
   - موديول يشير لمشروع داخلي في موديول تاني.
   - `Domain` يشير إلى Dapper أو ASP.NET.
   - Contracts تشير إلى كود Domain.

---

## 6. الـ Multi-Tenancy

### 6.1 التعرف على المستأجر
1. **JWT Claim `tid`**: المصدر الموثوق للطلبات المصادق عليها.
2. للطلبات غير المصادق عليها (تسجيل الدخول، استقبال حجوزات): النطاق الفرعي `{tenant}.domain` أو Header `X-Tenant`.
3. لو الـ Claim والـ Header اختلفوا: **ارفض الطلب** (403).
4. `TenantResolutionMiddleware` يحمّل المستأجر من الـ Catalog (Cache قصير) ويضبط `ITenantContext` (Scoped). مستأجر غير موجود أو موقوف يرجع Problem Details مناسب.

### 6.2 قاعدة الـ Catalog (`MarinaCatalog`)

| الجدول | الأعمدة الأساسية |
|---|---|
| `catalog.Tenants` | Id (GUID)، Code (فريد)، NameAr، NameEn، ConnectionStringEncrypted، Status (1 نشط، 2 موقوف، 3 قيد التجهيز)، TimeZoneId، SchemaVersion، CreatedAt |
| `catalog.TenantFeatures` (اختياري) | TenantId، FeatureCode (مثل Rentals، Mooring)، IsEnabled |

نص الاتصال لا يتخزن نصًا صريحًا: يتشفر (Data Protection أو أسرار البيئة).

### 6.3 مصنع الاتصال
```csharp
public interface ITenantContext { Guid TenantId { get; } string Code { get; } string TimeZoneId { get; } }

public interface IDbConnectionFactory
{
    // يفتح اتصالًا على داتابيز المستأجر الحالي فقط (من الـ Catalog)، أبدًا من مدخل العميل
    Task<DbConnection> OpenAsync(CancellationToken ct);
}
```

### 6.4 التجهيز والـ Migrations
**تجهيز مستأجر جديد (CLI أو Endpoint للأدمن):**
1. إنشاء الداتابيز.
2. تنفيذ سكريبتات DbUp حتى آخر نسخة.
3. بذر البيانات الأساسية: الأقسام، أنواع الضريبة (S/Z/E)، طرق الدفع، كتالوج الصلاحيات، الأدوار الأساسية.
4. إنشاء أول مستخدم أدمن (موظف + شخص + مستخدم).
5. تسجيل المستأجر في الـ Catalog بحالة نشط.

**الترقية عند كل نشر:** المرور على كل المستأجرين وتنفيذ سكريبتاتهم الناقصة. أي مستأجر تفشل ترقيته يتوقف ويتنبه عليه، ولا يوقف الباقي.
**قاعدة الـ Migrations:** تتكتب بأسلوب **Expand then Contract** (متوافقة مع النسخة القديمة من التطبيق) عشان الـ Rollback يفضل ممكن.

### 6.5 الوعي بالمستأجر في باقي الأجزاء
- **Cache**: المفتاح يبدأ بـ `tenantId`.
- **Background Jobs**: كل Job بياخد `tenantId` ويضبط السياق قبل التنفيذ. جوبات مثل معالج الـ Outbox تمر على كل المستأجرين.
- **Logs**: كل سطر فيه `TenantCode` (Serilog Enricher).
- **الملفات**: المسار `/{tenantCode}/...`.
- **إعدادات الشركة** (بيانات الشركة والعنوان الوطني): في جدول داخل داتابيز المستأجر، **بدل ملف JSON واحد**، لأن كل مستأجر له إعداداته.

### 6.6 الأمان والاختبار
- حساب SQL منفصل لكل داتابيز مستأجر بأقل صلاحيات (Defense in Depth).
- **اختبار تكاملي إلزامي**: إنشاء مستأجرين، وإثبات إن Token المستأجر A لا يقرأ ولا يكتب بيانات B في كل Endpoint رئيسي.
- Backup وRestore لكل داتابيز على حدة.

### 6.7 مراحل التنفيذ
- **v1:** مستأجر واحد فعليًا + كل الطبقات (Resolution، Factory، Catalog، CLI للتجهيز).
- **v2 (عند ظهور عميل تاني):** واجهة إدارة المستأجرين.
- **v3:** باقات وفوترة (لو اتحول لـ SaaS فعلًا).

---

## 7. CQRS + UoW + Dapper: طريقة الكتابة

### 7.1 الواجهات الأساسية
```csharp
public interface ICommand<TResponse> { }
public interface ICommandHandler<TCommand, TResponse> where TCommand : ICommand<TResponse>
{ Task<Result<TResponse>> Handle(TCommand command, CancellationToken ct); }

public interface IQuery<TResponse> { }
public interface IQueryHandler<TQuery, TResponse> where TQuery : IQuery<TResponse>
{ Task<Result<TResponse>> Handle(TQuery query, CancellationToken ct); }

public interface IUnitOfWork : IAsyncDisposable
{
    DbConnection Connection { get; }
    DbTransaction? Transaction { get; }
    Task BeginAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}
```

### 7.2 الـ Pipeline (Decorators)
- **Command:** Logging ثم Authorization (صلاحية ونطاق قسم) ثم Validation ثم **Transaction (UoW)** ثم Audit ثم Handler. بعد الـ Commit: نشر الأحداث وتفريغ الـ Outbox.
- **Query:** Logging ثم Authorization ثم Handler (اتصال قراءة، من غير Transaction).
- الـ Commit يحصل فقط لو `Result.IsSuccess`، غير كده Rollback.

### 7.3 جانب الكتابة (Commands)
- Handler واحد لكل Use Case. يشتغل على `IUnitOfWork.Connection` و`Transaction` الحاليين.
- **Aggregates غنية** فقط حيث فيه قواعد حقيقية: الفاتورة، الدفع، التذكرة، الحجز، عقد الرسو، حساب العمولات والحصص.
- **موديولات CRUD البسيطة** (الوظائف، أنواع المستندات، تصنيفات المصروفات...): Handler + Dapper مباشرة، من غير Aggregates.
- **ممنوع Generic Repository.** Repository محدد لكل Aggregate ولو في حاجة.

### 7.4 جانب القراءة (Queries)
- Dapper مباشر وإسقاط في DTOs، من غير المرور بالـ Domain.
- فعّل `READ_COMMITTED_SNAPSHOT` على الداتابيز (بدل `NOLOCK`).
- ترقيم الصفحات: `OFFSET/FETCH` بترتيب ثابت، و**Keyset** للجداول الكبيرة (AuditLog، MoneyTransactions).

### 7.5 قواعد Dapper
- **Parameters دائمًا**، ولا دمج نصوص في الـ SQL. الترتيب الديناميكي من قائمة بيضاء.
- لا `SELECT *`. الـ SQL في ثوابت أو ملفات مدمجة بجانب الـ Handler.
- `CommandDefinition` مع `CancellationToken` في كل استدعاء.
- Type Handlers لـ `DateOnly` و`TimeOnly` لو لزم حسب إصدار Dapper.
- اختبار تكاملي لكل استعلام مهم عشان ينكشف أي انحراف بين الـ SQL والسكيما.

### 7.6 التزامن والترقيم
- **التزامن المتفائل:** `UPDATE ... WHERE Id=@Id AND RowVer=@RowVer`. لو 0 صفوف ينتج Conflict (409).
- **أرقام الفواتير والتذاكر:** جدول `core.DocumentSequences` يتزود **داخل نفس الـ Transaction** بقفل (`UPDLOCK`)، من غير `IDENTITY` أو `SEQUENCE` لأنهم بيسيبوا فجوات.
- **منع الحجز المزدوج للأصل:** داخل الـ Transaction، قفل صف الأصل (`UPDLOCK`) ثم فحص التداخل مع التذاكر والصيانة قبل الإدخال.
- **التكرار (Idempotency):** `Idempotency-Key` على دفعات الـ POST، و`(SourceId, ExternalRef)` للحجوزات المستوردة.

### 7.7 الأحداث والـ Outbox
- أحداث نفس الموديول: In-Process بعد الـ Commit.
- بين الموديولات أو للأنظمة الخارجية: جدول `core.OutboxMessages` ومعالج في الخلفية (Retry، Handlers تتحمل التكرار).
- **نبدأ من غير Outbox** ونضيفه في المرحلة 4 عند أول حاجة غير متزامنة فعلًا.

---

## 8. SOLID عمليًا

| المبدأ | التطبيق في المشروع |
|---|---|
| **S** | Handler لكل Use Case. الحسابات في Services منفصلة: `InvoiceCalculator`, `PriceResolver`, `CommissionCalculator`, `RevenueShareCalculator` |
| **O** | إضافة مصدر حجز جديد = Adapter جديد يطبق `IBookingSourceAdapter`، وإضافة وسيلة دفع = صف بيانات، بدون تعديل الكود الأساسي |
| **L** | أي تنفيذ لـ `IBookingSourceAdapter` أو `IFileStorage` يقدر يحل محل التاني من غير مفاجآت |
| **I** | واجهات صغيرة محددة (`IPriceResolver`, `IBilling`) بدل `IService` عملاقة |
| **D** | الـ Domain والـ Application يعتمدوا على واجهات. الـ Dapper وASP.NET في الـ Infrastructure فقط، والربط في الـ Composition Root |

**ضوابط ضد الـ Over-Engineering** (مهمة لمطور واحد):
- مفيش واجهة لكل كلاس. نضيف Abstraction عند وجود تنفيذ تاني أو الحاجة لاختبار.
- مفيش AutoMapper: Mapping يدوي أو Dapper Projections.
- الـ DDD الكامل فقط في الموديولات المالية والتشغيلية الحرجة.

---

## 9. الجوانب المشتركة

**المصادقة:** JWT Access Token قصير العمر + Refresh Token بتدوير (جدول `sec.RefreshTokens`)، وتشفير الباسورد Argon2id (أو PBKDF2 المدمج). أعمدة القفل في `sec.Users` تُستخدم فعلًا.

**الصلاحيات:**
- `[RequirePermission("tickets.create")]` على الـ Command أو الـ Endpoint.
- الصلاحيات الفعلية = صلاحيات الأدوار + الاستثناءات (`UserPermissionOverrides`)، **والمنع يكسب**. تتخزن في Cache وتتجدد عند أي تغيير.
- **نطاق الأقسام:** `IDataScope.AllowedDepartmentIds` يتحقن في كل استعلام (`WHERE DepartmentId IN @ids`) ومغطى باختبارات.

**التحقق والأخطاء:**
- FluentValidation لكل Command.
- الأخطاء المتوقعة (Business Rules) تُرجع `Result.Failure(Error)` وليس Exceptions. الـ Exceptions للأخطاء غير المتوقعة فقط.
- Global Exception Handler يرجع **Problem Details** مع `traceId` (رقم الخطأ اللي الكاشير يقوله للدعم)، ويسجل ويرسل تنبيهًا.
- خريطة الأخطاء: تحقق 400/422، غير موجود 404، تعارض أو تكرار 409، ممنوع 403.

**المراجعة (Audit):** أي Command يعلّم نفسه `IAuditable` يكتب في `sec.AuditLog` (قيم قديمة وجديدة JSON) **داخل نفس الـ Transaction**.

**الفلوس:**
- `decimal` فقط. دالة واحدة `MoneyMath.Round` بـ `MidpointRounding.AwayFromZero` لخانتين، تُحسب الضريبة **لكل بند** ثم تُجمع (زي `InvoiceLines`).
- **سياسة التقريب وهل الأسعار شاملة الضريبة تتحدد مع محاسب العميل قبل الكتابة.**
- اختبارات "Golden" بفواتير حقيقية من النظام القديم.
- **الحسابات المالية في الـ Backend فقط**، والـ Frontend لا يحسب.

**الوقت:** تخزين UTC (`SYSUTCDATETIME`) و`IClock` للاختبار، والعرض حسب `TimeZoneId` للمستأجر.

**اللغات:** الـ API يرجع رمز خطأ ورسالة افتراضية بالعربي، والـ Frontend يترجم.

**الملفات:** `IFileStorage` (قرص محلي حاليًا، مسار لكل مستأجر)، تخزين الـ SHA-256، والتحقق من النوع والحجم.

---

## 10. اتفاقيات الـ REST API

- المسار: `/api/v1/{resource}`، أسماء جمع بصيغة kebab-case. الإجراءات كمسار فرعي: `POST /api/v1/tickets/{id}/cancel`.
- ترقيم الصفحات: `page` و`pageSize` (الحد الأقصى 100) والرد `{ items, total, page, pageSize }`.
- الترتيب والفلترة: حقول من قائمة بيضاء فقط (`sort=-createdAt`).
- التزامن: `ETag` من `RowVer`، و`If-Match` على التعديل والحذف.
- `Idempotency-Key` على POST للدفعات واستيراد الحجوزات.
- الأخطاء: Problem Details (RFC 9457) فيه `code` و`errors` و`traceId`.
- التواريخ ISO 8601 بـ UTC، والمبالغ أرقام بدقة خانتين.
- OpenAPI موثق، ويتولد منه عميل TypeScript تلقائيًا.
- Health: `/health/live` و`/health/ready`. Rate Limiting وCORS صارم وHTTPS وSecurity Headers.

---

## 11. استراتيجية الاختبار

| النوع | التفاصيل |
|---|---|
| Unit | الـ Domain والحسابات (تسعير، عمولة، حصص، ضرائب، تقريب) + اختبارات Golden |
| Integration | **داتابيز SQL Server حقيقية** عبر Testcontainers، وتطبّق سكريبتات DbUp الفعلية (فتتختبر الـ Migrations أيضًا). تنظيف بين الاختبارات (Respawn أو Rollback) |
| API | `WebApplicationFactory` على Endpoints رئيسية بدورة كاملة (صلاحيات، أخطاء، تزامن) |
| Architecture | حدود الموديولات واتجاه الاعتماد |
| Tenant Isolation | مستأجران وإثبات عدم التسريب (القسم 6.6) |
| CI | بناء + اختبارات + `dotnet format` + فحص الحزم المصابة (`dotnet list package --vulnerable`) |

---

## 12. النشر والتشغيل (On-Prem)

- **السيرفران:** الأول للتطبيق والداتابيز، والثاني نسخة احتياطية ساخنة ومكان للـ Backup.
- **نسخ احتياطي ليلي مشفر** لكل داتابيز مستأجر + **نسخة خارج موقع العميل**، مع اختبار استرجاع شهري.
- **النشر:** سكريبت واحد (تحديث الملفات، تنفيذ الـ Migrations، فحص `/health/ready`، Rollback عند الفشل). على Linux يُفضل Docker Compose، وعلى Windows الخدمة (Windows Service).
- **المراقبة:** Serilog (ملفات يومية 30 يومًا)، تنبيه بإيميل للأخطاء الجسيمة (مجمّع، وبـ `traceId`)، أو GlitchTip.
- **الشبكة:** الـ API **لا يُفتح للإنترنت مباشرة**. الوصول عن بعد عبر VPN أو Tunnel. الحجوزات الخارجية تُسحب بمهمة خلفية (اتصال خارج فقط) وبوابة الملاك لاحقًا تطبيق منفصل بقراءة محدودة.

---

## 13. خارطة الطريق

| المرحلة | المحتوى | المخرجات | تقدير أولي |
|---|---|---|---|
| **0 الأساسيات** | هيكل المشروع، CI، الـ Building Blocks، الـ Tenancy، DbUp، هيكل المصادقة، الاختبارات المعمارية. **Spike:** أمر واستعلام كاملين (إنشاء عميل) على مستأجرين | إثبات التكامل بين Tenancy وCQRS وUoW وDapper | 2 إلى 3 أسابيع |
| **1 البيانات الأساسية** | Identity (دخول، أدوار، صلاحيات)، Platform، Hr، Crm، Procurement، Fleet | شاشات الإدارة الأساسية جاهزة API | 3 إلى 4 أسابيع |
| **2 شريحة المبيعات** | Pricing، التذاكر والمرافقين، الفواتير والدفع، ورديات الكاشير، دفاتر العمولات والحصص | بيع تذكرة من الأول للآخر بحسابات صحيحة (اختبارات Golden) | 5 إلى 6 أسابيع |
| **3 الخزن والمصروفات** | الحسابات والحركات، تسوية مزودي الدفع، المصروفات، تسوية الملاك (تحتاج إضافة جداول) | دورة مالية كاملة | 3 إلى 4 أسابيع |
| **4 العقود والإيجار والحجز** | عقود الرسو والاستحقاقات، الإيجار، استقبال الحجوزات الخارجية، الـ Outbox | تغطية التشغيل بالكامل | 4 إلى 5 أسابيع |
| **5 التقارير والتثبيت** | التقارير، مراجعة الأداء والأمان، تمرين استرجاع، سكريبتات النشر، **نقل بيانات النظام القديم** وتسوية الأرقام | جاهزية للتسليم | 3 إلى 4 أسابيع |

**الإجمالي:** حوالي 20 إلى 26 أسبوعًا للـ Backend، **من غير** الـ Frontend ولا وقت اعتماد العميل. التقدير يتراجع بعد نهاية المرحلة 2 بأرقام فعلية.

---

## 14. إضافات مطلوبة على المخطط قبل توليد SQL

- `core.DocumentSequences` (ترقيم الفواتير والتذاكر بلا فجوات).
- `core.OutboxMessages` (والـ Inbox لو لزم).
- `sec.RefreshTokens`.
- `core.TenantSettings` (بيانات الشركة والعنوان الوطني وإعدادات الفوترة لكل مستأجر).
- جداول **صرف مستحقات الملاك** (ما تم دفعه فعليًا، لأن `RevenueShareLedger` يسجل المستحق فقط).
- قاعدة `MarinaCatalog` منفصلة (القسم 6.2).
- قيود CHECK المذكورة في الـ notes، والـ Filtered Indexes، والـ Views العامة للتقارير.

---

## 15. القرارات المفتوحة

1. **محرك الداتابيز:** SQL Server (الافتراضي هنا) أم PostgreSQL؟ التغيير يعني تعديل أنواع الأعمدة والـ SQL، ومميزاته ترخيص أرخص وقيود عدم التداخل التعريفية.
2. **هيكل الاستضافة:** مستأجرون متعددون على نفس السيرفر، أم تنصيب مستقل لكل عميل؟ (يؤثر على الـ Catalog.)
3. **سيرفرات العميل:** Windows أم Linux؟ (يحدد طريقة النشر.)
4. **الأسعار شاملة الضريبة أم لا؟** وسياسة التقريب (مع المحاسب).
5. **مصدر الحجز الخارجي:** غير محدد لسه.
6. **سياسة الإلغاء** واسترجاع العربون.
7. **نموذج تسوية الملاك:** دوري أم عند الطلب؟

---

## 16. المخاطر

| الخطر | الأثر | التخفيف |
|---|---|---|
| زحف النطاق (68 شاشة تقريبًا) | تأخير | تسليم بالمراحل، ومرحلة 2 كشريحة اختبار حقيقية |
| اعتماد دائري بين Operations وFinance | تشابك الكود | القسم 5 (البند 4) + اختبارات معمارية |
| اختلاف أرقام الفواتير عن المحاسب | فقدان ثقة | سياسة تقريب مبكرة + Golden tests |
| تسريب بيانات بين المستأجرين | حرج | اتصال من الـ Catalog فقط + اختبارات العزل + حساب SQL لكل مستأجر |
| فشل Migration على مستأجر | توقف | Expand/Contract + إيقاف المستأجر المتأثر فقط + تنبيه |
| انحراف SQL عن السكيما (بدون ORM) | أخطاء وقت التشغيل | اختبارات تكاملية على كل استعلام مهم |
| مطور واحد | نقطة فشل وحيدة | توثيق (ADRs)، أتمتة النشر، اختبارات |
| تشغيل On-Prem | فقد بيانات أو تعطل | Backup خارجي + اختبار استرجاع + مراقبة |

---

## 17. تعريف الإنجاز (Definition of Done)

- [ ] الكود يبني من غير تحذيرات، وكل الاختبارات (Unit، Integration، Architecture، Tenant Isolation) ناجحة.
- [ ] الـ Command له Validator و`[RequirePermission]` ونطاق قسم عند اللزوم.
- [ ] تغييرات الحالة تكتب في `AuditLog`.
- [ ] سكريبت Migration جديد (Expand/Contract) واختبره على Tenant جديد وآخر مرقّى.
- [ ] الاستعلامات بـ Parameters، وبدون `SELECT *`.
- [ ] الأخطاء بصيغة Problem Details مع رمز خطأ.
- [ ] OpenAPI محدث، وعميل TypeScript اتولد من جديد.
- [ ] أي قرار معماري جديد متسجل في `docs/adr/`.

---

## ملحق: حزم مقترحة

راجع **الإصدار والترخيص** لكل حزمة قبل الاعتماد (بعض المكتبات الشائعة غيرت شروط ترخيصها في السنوات الأخيرة):

`Dapper` · `Microsoft.Data.SqlClient` · `DbUp` · `FluentValidation` · `Serilog.AspNetCore` · `Scrutor` (للـ Decorators) · `Hangfire` أو `Quartz` (المهام الخلفية) · `NetArchTest.Rules` · `Testcontainers` (MsSql) · `Respawn` · `xUnit` · `Microsoft.AspNetCore.OpenApi` · مكتبة Argon2 أو `PasswordHasher` المدمج.

**الإطار:** أحدث إصدار LTS من .NET وقت التنفيذ (راجع صفحة الدعم الرسمية قبل البدء).
