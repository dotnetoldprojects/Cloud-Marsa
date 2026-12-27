# Marsa Al-Lulua ERP — Backend API

مشروع **.NET 10 REST API** مبني على خطة `marina-erp-technical-plan.md` (Modular Monolith + Multi-Tenant + CQRS خفيف + Unit of Work + Dapper + DbUp).

> **أهم حاجة:** أول ما تشغّل المشروع، النظام بيتأكد لوحده إن قواعد البيانات مش موجودة، ينشئها، يشغّل كل الـ Migrations، يزرع البيانات الأساسية، وينشئ مستخدم الأدمن. مفيش أي خطوة يدوية.

---

## التشغيل

المتطلبات:
- .NET SDK **10.0.401** (مثبت في `global.json`)
- SQL Server (محلي أو سيرفر) والوصول ليه متاح

```powershell
dotnet run --project src/Marina.Api
```

عند أول تشغيل هيحصل الآتي تلقائيًا (Startup Provisioning):

1. يتأكد إن قاعدة الكتالوج `MarinaCatalog` موجودة، وينشئها لو مش موجودة.
2. يشغّل migrations الكتالوج (`db/catalog`).
3. يسجّل المستأجر الافتراضي `allulua` في `catalog.Tenants`.
4. ينشئ قاعدة المستأجر `Marina_allulua` لو مش موجودة.
5. يشغّل 13 سكريبت migration بالترتيب (`db/tenant/V001` → `V013`): السكيما (55 جدول + 9 إضافات)، القيود، الفهارس، الـ Views، والبيانات الأساسية.
6. ينشئ أول مستخدم أدمن (Party + Employee + User + دور Admin) لو مش موجود.
7. يعلّم المستأجر `Active` ويبدأ السيرفر على `http://localhost:5080`.

وأي تشغيل بعد كده بيتأكد من وجود القواعد، ويشغّل أي سكريبتات جديدة ناقصة بس، من غير ما يمسح أو يكرر حاجة (Idempotent).

### روابط بعد التشغيل

| الرابط | الوصف |
|---|---|
| `http://localhost:5080/scalar/v1` | واجهة Scalar لتجربة الـ API |
| `http://localhost:5080/openapi/v1.json` | OpenAPI JSON |
| `http://localhost:5080/health/live` | فحص إن التطبيق شغال |
| `http://localhost:5080/health/ready` | فحص الكتالوج + قاعدة المستأجر + كلمة سر التشفير |
| `GET /api/v1/departments` | الأقسام (القوارب / الدباب البحري) — يتطلب تسجيل الدخول |
| `GET /api/v1/context` | المستأجر اللي اتحل للطلب الحالي — يتطلب تسجيل الدخول |
| `POST /api/v1/auth/login` | تسجيل الدخول والحصول على Access Token + Refresh Token |
| `GET /api/v1/identity/users` | قائمة المستخدمين — تتطلب صلاحية `users.view` |
| `GET /api/v1/parties` | قائمة الأشخاص (أفراد/شركات) — تتطلب صلاحية `parties.view` |
| `GET /api/v1/documents` | قائمة المستندات — تتطلب صلاحية `documents.view` |
| `GET /api/v1/employees` | قائمة الموظفين — تتطلب صلاحية `employees.view` |
| `GET /api/v1/customers` | قائمة العملاء — تتطلب صلاحية `customers.view` |
| `GET /api/v1/suppliers` | قائمة الموردين — تتطلب صلاحية `suppliers.view` |
| `GET /api/v1/assets` | قائمة الأصول (القوارب/اليخوت/الدباب) — تتطلب صلاحية `assets.view` |

المستأجر الافتراضي بيتحدد من `X-Tenant` header أو من الـ `tid` claim جوه الـ Access Token، ولو الاتنين موجودين ولازم يتطابقوا؛ ولو مفيش حاجة بيرجع للمستأجر الافتراضي في التطوير (`Tenancy:AllowDefaultFallback`).

### بيانات الدخول الابتدائية

- المستخدم: `admin`
- كلمة المرور: `Admin@12345`
- `MustChangePassword = 1` في جدول `sec.Users`

> أول تسجيل دخول للأدمن هيرجع `mustChangePassword: true`، وأي Endpoint محمي هيرجع `403 PASSWORD_CHANGE_REQUIRED` لحد ما يتغيّر البواسورد عن طريق `POST /api/v1/auth/change-password`. غيّر `Provisioning:Admin:Password` و`Jwt:SigningKey` قبل أي تشغيل حقيقي.

---

## المصادقة والصلاحيات (Auth — المرحلة الأولى من Identity)

### الـ Endpoints

| Method | Path | Auth | الوصف |
|---|---|---|---|
| `POST` | `/api/v1/auth/login` | Anonymous | Body: `{ "userName": "admin", "password": "..." }` → يرجع `tokens` (access + refresh) و`user` (أدوار/صلاحيات/إدارات) |
| `POST` | `/api/v1/auth/refresh` | Anonymous | Body: `{ "refreshToken": "..." }` → يدوّر الـ Refresh Token ويصدر زوج جديد |
| `GET` | `/api/v1/auth/me` | Bearer | بيانات المستخدم الحالي من الداتابيز (مسموح حتى لو `MustChangePassword`) |
| `POST` | `/api/v1/auth/change-password` | Bearer | Body: `{ "currentPassword": "...", "newPassword": "..." }` → يغيّر الباسورد، يلغي كل رموز التحديث القديمة، ويرجع زوج رموز جديد |
| `POST` | `/api/v1/auth/logout` | Bearer | Body اختياري: `{ "refreshToken": "..." }` لإلغاء جهاز واحد، أو `{ "allDevices": true }` لإلغاء كل الأجهزة وزيادة `TokenVersion` |

### إدارة المستخدمين والأدوار والصلاحيات

| Method | Path | الصلاحية | الوصف |
|---|---|---|---|
| `GET` | `/api/v1/identity/users` | `users.view` | قائمة المستخدمين مع أدوارهم |
| `GET` | `/api/v1/identity/users/{id}` | `users.view` | تفاصيل مستخدم: الأدوار، الإدارات، الصلاحيات الفعّالة، والاستثناءات |
| `POST` | `/api/v1/identity/users` | `users.manage` | Body: `{ "userName", "password", "fullNameAr", "mobile?", "email?", "jobId?", "roleIds": [..], "departmentIds": [..] }` → ينشئ Party + Employee + User + الأدوار والإدارات. كلمة المرور مؤقتة و`MustChangePassword=1` (لو `jobId` مش محدد بياخد وظيفة "موظف") |
| `PUT` | `/api/v1/identity/users/{id}` | `users.manage` | Body: `{ "fullNameAr", "mobile?", "email?", "jobId?", "isActive", "roleIds": [..], "departmentIds": [..] }` → تحديث البيانات والأدوار والإدارات. تعطيل المستخدم يلغي كل رموز التحديث بتاعته. محمي من: تعطيل النفس، إزالة دور Admin من آخر أدمن نشط |
| `POST` | `/api/v1/identity/users/{id}/reset-password` | `users.manage` | Body: `{ "newPassword": "..." }` → يعيّن باسورد مؤقت، يعلّم `MustChangePassword=1`، يلغي كل جلسات المستخدم (`AdminReset`) |
| `GET` | `/api/v1/identity/roles` | `users.view` | كل الأدوار مع صلاحياتها وعدد المستخدمين في كل دور |
| `POST` | `/api/v1/identity/roles` | `roles.manage` | Body: `{ "name", "permissionCodes": ["users.view", ...] }` → دور مخصص جديد |
| `PUT` | `/api/v1/identity/roles/{id}` | `roles.manage` | Body: `{ "name"?, "permissionCodes": [..] }` → تعديل اسم/صلاحيات دور. `Admin` غير قابل للتعديل، وأدوار النظام لا يتغيّر اسمها |
| `DELETE` | `/api/v1/identity/roles/{id}` | `roles.manage` | حذف دور مخصص غير مرتبط بمستخدمين (وإلا `409 ROLE_IN_USE`) |
| `GET` | `/api/v1/identity/permissions` | `users.view` | كتالوج الصلاحيات (47 صلاحية) |
| `PUT` | `/api/v1/identity/users/{id}/permissions/{code}` | `users.manage` | Body: `{ "isGranted": true \| false }` → منح أو منع صلاحية استثنائية لمستخدم (المنع يفوز). يمنع تعديل صلاحياتك الاستثنائية بنفسك |
| `DELETE` | `/api/v1/identity/users/{id}/permissions/{code}` | `users.manage` | إزالة استثناء صلاحية لمستخدم |
| `GET` | `/api/v1/identity/audit-logs` | `audit.view` | سجل المراجعة (الأحدث أولًا) مع ترقيم صفحات وفلاتر: `page`, `pageSize` (1–100), `userId`, `action` (1 إنشاء، 2 تعديل، 3 حذف، 4 إلغاء، 5 اعتماد، 6 تسجيل دخول، 7 أخرى), `entityName`, `fromUtc`, `toUtc` |

> ملاحظات: **الصلاحيات الفعّالة** للتوكن بتتحسب وقت إصداره (Login/Refresh/ChangePassword)، وأي تغيير في أدوار المستخدم أو صلاحيات دوره أو استثناءاته بيلغي الـ Access Token الحالي فورًا (`401 SESSION_REVOKED`)؛ الـ Refresh Token بيفضل شغال وبيجيب توكن جديد بالصلاحيات الجديدة. جدول `sec.UserPermissionOverrides` مدعوم بقاعدة **المنع يفوز (Deny wins)**.
> كل عمليات إنشاء/تعديل/حذف/إعادة تعيين الباسورد وضبط الاستثناءات للمستخدمين والأدوار تتسجّل في `sec.AuditLog`.

### تفاصيل التنفيذ

- **JWT HS256:** Claims: `sub` (UserId)، `name` (الاسم العربي)، `preferred_username`، `tid` (كود المستأجر — بيستخدمه `TenantResolutionMiddleware`)، `role` لكل دور، `perm` لكل صلاحية فعّالة، `mcp` (MustChangePassword)، `ver` (TokenVersion)، `jti`. مدة الـ Access Token = `Jwt:AccessTokenMinutes` (افتراضي 15 دقيقة).
- **الصلاحيات الفعّالة:** `RolePermissions` للأدوار + `UserPermissionOverrides` بقاعدة **المنع يفوز (Deny wins)**. الـ Endpoint بيتحمي بـ `.RequireAuthorization("Permission:<code>")` (مثال: `Permission:users.view`) عن طريق `PermissionPolicyProvider` + `PermissionAuthorizationHandler` في موديول Identity.
- **Refresh Tokens:** مخزّنة كـ SHA-256 hash فقط في `sec.RefreshTokens` (العمود `TokenHash binary(32)`) مع `FamilyId` ومدة `Jwt:RefreshTokenDays` (افتراضي 7 أيام). عند الاستخدام بيتدوّر (Rotation) والقديم بيتعلّم `RevokedAt` + `ReplacedByTokenId`. لو رمز قديم اتعاد استخدامه → النظام يفتكر سرقة ويلغي **كل العائلة**.
- **قفل الحساب:** بعد `Jwt:MaxFailedAttempts` (5) محاولات فاشلة بيتقفل الحساب `Jwt:LockoutMinutes` (15 دقيقة) ويرجع `403 ACCOUNT_LOCKED`.
- **MustChangePassword:** `MustChangePasswordMiddleware` يمنع كل `/api` (ما عدا `change-password` و`me` و`logout`) ويرجع `403 PASSWORD_CHANGE_REQUIRED`.
- **التحقق الفوري من الجلسة:** `SessionValidationMiddleware` بيفحص مع كل طلب محمي إن المستخدم لسه `IsActive` و`TokenVersion` في التوكن مطابق للداتابيز؛ لو لأ → `401 SESSION_REVOKED`. ده بيخلي `logout-all` والتعطيل وإعادة تعيين/تغيير الباسورد وتغيير الأدوار أو الصلاحيات يقطعوا الـ Access Token **فورًا**. (تكلفة إضافية: استعلام خفيف على المفتاح الأساسي `sec.Users` لكل طلب محمي).
- **AuditLog:** كل عمليات الدخول الناجحة/الفاشلة، التجديد، الخروج، وتغيير كلمة المرور، وعمليات إدارة المستخدمين والأدوار والاستثناءات تتسجل في `sec.AuditLog` وتُعرض من `GET /api/v1/identity/audit-logs`.
- **أخطاء موحّدة:** كل الأخطاء Problem Details (`application/problem+json`) مع `code` و`traceId` ورسالة عربية.
- **Scalar:** زرار Authorize موجود في الواجهة (JWT Bearer) — بعد `login` انسخ `accessToken` وحطه في Authorize.

### تجربة سريعة بـ PowerShell

```powershell
$base = 'http://localhost:5080'
$login = Invoke-RestMethod -Method Post -Uri "$base/api/v1/auth/login" -ContentType 'application/json' -Body '{"userName":"admin","password":"Admin@12345"}'
$token = $login.tokens.accessToken

# أول مرة: 403 PASSWORD_CHANGE_REQUIRED
Invoke-RestMethod "$base/api/v1/departments" -Headers @{ Authorization = "Bearer $token" }

# تغيير كلمة المرور (يرجع توكن جديد)
$changed = Invoke-RestMethod -Method Post -Uri "$base/api/v1/auth/change-password" -Headers @{ Authorization = "Bearer $token" } -ContentType 'application/json' -Body '{"currentPassword":"Admin@12345","newPassword":"Admin@2026x"}'
$newToken = $changed.accessToken

# الآن يشتغل
Invoke-RestMethod "$base/api/v1/departments" -Headers @{ Authorization = "Bearer $newToken" }
Invoke-RestMethod "$base/api/v1/identity/users" -Headers @{ Authorization = "Bearer $newToken" }
```

> ملاحظات أمنية: `Jwt:SigningKey` في `appsettings.json` هو مفتاح تطوير فقط — في الإنتاج لازم يتغيّر عن طريق `Jwt__SigningKey` (Env var أو Secret Manager). الـ Access Token بيتحقق منه محليًا (التوقيع والمدة) + فحص خفيف لـ `TokenVersion` و`IsActive` في الداتابيز مع كل طلب محمي؛ عشان كده `logout-all` والتعطيل وإعادة تعيين الباسورد وتغيير الأدوار/الصلاحيات بيلغوا الـ Access Token فورًا (`401 SESSION_REVOKED`)، أما `logout` لجهاز واحد فبيلغي الـ Refresh Token بتاعه بس ويسيب الـ Access Token شغال لحد انتهاء صلاحيته (≤ 15 دقيقة).

---

## موديول Platform (البيانات الأساسية)

| Method | Path | الصلاحية | الوصف |
|---|---|---|---|
| `GET` | `/api/v1/departments` | تسجيل الدخول فقط | قائمة الأقسام (مزروعة: `BOATS` / `JETSKI`) |
| `POST` | `/api/v1/departments` | `settings.manage` | إضافة قسم: `code` (A-Z أو أرقام أو `_` من 2–20، بيتحول لحروف كبيرة)، `nameAr` (≤80)، `nameEn?` (≤80)، `isActive?` (افتراضي true) |
| `PUT` | `/api/v1/departments/{id}` | `settings.manage` | تعديل قسم (نفس الحقول) |
| `GET` | `/api/v1/document-types` | تسجيل الدخول فقط | أنواع المستندات وهل النوع يتطلب تاريخ انتهاء (`requiresExpiry`) |
| `POST` | `/api/v1/document-types` | `settings.manage` | إضافة نوع مستند: `nameAr` (≤80)، `requiresExpiry?` (افتراضي false) |
| `PUT` | `/api/v1/document-types/{id}` | `settings.manage` | تعديل نوع مستند |
| `GET` | `/api/v1/tax-rates` | تسجيل الدخول فقط | فئات الضريبة (`S` / `Z` / `E` مزروعة) |
| `POST` | `/api/v1/tax-rates` | `settings.manage` | إضافة فئة ضريبة: `code` (A-Z أو أرقام من 1–10، بيتحول لحروف كبيرة)، `nameAr` (≤50)، `ratePercent` (0–100)، `isActive?` (افتراضي true) |
| `PUT` | `/api/v1/tax-rates/{id}` | `settings.manage` | تعديل فئة ضريبة |
| `GET` | `/api/v1/parties` | `parties.view` | قائمة الأشخاص مع فلاتر: `page`، `pageSize` (1–100)، `search` (اسم/هوية/موبايل/إيميل)، `partyKind` (1 فرد / 2 شركة)، `isActive` |
| `GET` | `/api/v1/parties/{id}` | `parties.view` | تفاصيل شخص |
| `POST` | `/api/v1/parties` | `parties.manage` | إضافة شخص: `partyKind` (1/2)، `fullNameAr` (≤150)، `fullNameEn?` (≤150)، `nationalIdType?` (1–3) مع `nationalId?` (لازم الاتنين مع بعض)، `nationalIdExpiry?`، `birthDate?` (≤ اليوم)، `mobile?` (≤20)، `email?`، `address?` (≤300)، `taxNumber?` (≤20)، `isActive?` (افتراضي true) |
| `PUT` | `/api/v1/parties/{id}` | `parties.manage` | تعديل بيانات الشخص أو إيقافه (`isActive=false`). مفيش حذف — الإيقاف هو البديل |
| `GET` | `/api/v1/documents` | `documents.view` | قائمة المستندات مع فلاتر: `page`، `pageSize`، `partyId`، `assetId`، `expenseId`، `contractId`، `documentTypeId`، `expiringBefore` (تاريخ)، `search` |
| `GET` | `/api/v1/documents/{id}` | `documents.view` | تفاصيل مستند |
| `POST` | `/api/v1/documents` | `documents.manage` | إضافة مستند: جهة **واحدة فقط** من `partyId`/`assetId`/`expenseId`/`contractId` + `documentTypeId` + `title` + `storagePath` + `contentType?` + `sizeBytes?` (≥0) + `sha256?` (64 حرف hex) + `issuedOn?` + `expiresOn?` + `notes?` (≤500) |
| `PUT` | `/api/v1/documents/{id}` | `documents.manage` | تعديل مستند (نفس الحقول) |
| `DELETE` | `/api/v1/documents/{id}` | `documents.manage` | حذف مستند (`204`) |
| `GET` | `/api/v1/tenant-settings` | تسجيل الدخول فقط | إعدادات الشركة: الاسم، السجل التجاري، الرقم الضريبي، العنوان الوطني، التواصل، العملة، المنطقة الزمنية، هل الأسعار شاملة الضريبة |
| `PUT` | `/api/v1/tenant-settings` | `settings.manage` | تحديث إعدادات الشركة: `companyNameAr` (≤200)، `companyNameEn?` (≤200)، `taxRegistrationNo?` (≤30)، `commercialRegistrationNo?` (≤30)، `nationalAddress?` (≤300)، `phone?` (≤30)، `email?`، `currencyCode` (3 حروف)، `timeZoneId` (منطقة زمنية معروفة)، `pricesIncludeTax` |

قواعد المستندات:
- جهة واحدة بالظبط (`DOCUMENT_PARENT_INVALID`)، ونوع المستند لازم يكون موجود (`DOCUMENT_TYPE_NOT_FOUND`).
- لو النوع `requiresExpiry=true` لازم `expiresOn` (`EXPIRY_DATE_REQUIRED`)، و`expiresOn` لا يسبق `issuedOn` (`EXPIRY_BEFORE_ISSUE`).
- `sha256` لازم 64 حرف hex (`INVALID_SHA256`)، و`storagePath` و`title` مطلوبين.
- لو `partyId` مش موجود → `404 PARTY_NOT_FOUND`؛ لو جهة FK تانية (أصل/مصروف/عقد) مش موجودة → `400 PARENT_NOT_FOUND`.

أكواد أخطاء Platform: `DEPARTMENT_CODE_TAKEN` / `DOCUMENT_TYPE_NAME_TAKEN` / `TAX_RATE_CODE_TAKEN` / `NATIONAL_ID_TAKEN` (`409`)، `DEPARTMENT_NOT_FOUND` / `DOCUMENT_NOT_FOUND` / `DOCUMENT_TYPE_NOT_FOUND` / `TAX_RATE_NOT_FOUND` / `PARTY_NOT_FOUND` / `TENANT_SETTINGS_NOT_FOUND` (`404`)، و`VALIDATION_ERROR` (`400`).

كل عمليات الإضافة/التعديل/الحذف في Platform تتسجل في `sec.AuditLog` بأسماء كيانات `Department`, `DocumentType`, `TaxRate`, `Party`, `Document`, `TenantSettings`، وتظهر في `GET /api/v1/identity/audit-logs?entityName=...`.

---

## موديول Hr (الوظائف والموظفين)

| Method | Path | الصلاحية | الوصف |
|---|---|---|---|
| `GET` | `/api/v1/jobs` | تسجيل الدخول فقط | قائمة الوظائف (مزروعة: مدير النظام، مشرف، كاشير، محاسب، موظف) |
| `POST` | `/api/v1/jobs` | `employees.manage` | إضافة وظيفة: `nameAr` (≤80) |
| `PUT` | `/api/v1/jobs/{id}` | `employees.manage` | تعديل اسم وظيفة |
| `GET` | `/api/v1/employees` | `employees.view` | قائمة الموظفين مع فلاتر: `page`، `pageSize`، `search` (اسم/موبايل/إيميل/هوية الشخص)، `jobId`، `departmentId`، `activeOnly` (true = بدون تاريخ انتهاء خدمة) |
| `GET` | `/api/v1/employees/{id}` | `employees.view` | تفاصيل موظف |
| `POST` | `/api/v1/employees` | `employees.manage` | إضافة موظف لشخص موجود: `partyId`، `jobId`، `departmentId?`، `hireDate?` (افتراضي اليوم)، `terminationDate?`، `baseSalary?`، `housing?`، `transportation?` (كلها ≥0 وافتراضها 0) |
| `PUT` | `/api/v1/employees/{id}` | `employees.manage` | تعديل موظف: `jobId`، `departmentId?`، `hireDate?`، `terminationDate?`، `baseSalary?`، `housing?`، `transportation?` |

- `totalSalary` = `baseSalary + housing + transportation` (محسوب في الداتابيز)، و`isActive` = مفيش `terminationDate`.
- الراتب والبدلات لازم بين 0 و`999,999,999,999.99`، وتواريخ سنة 1900–2200، و`terminationDate` لا يسبق `hireDate` (`TERMINATION_BEFORE_HIRE`).
- منع تكرار الموظف لنفس الشخص (`409 EMPLOYEE_PARTY_TAKEN`)، ومنع تعيين شخص غير نشط (`400 PARTY_INACTIVE`).
- أكواد أخطاء: `JOB_NAME_TAKEN` (`409`)، `EMPLOYEE_NOT_FOUND` / `JOB_NOT_FOUND` عند تعديل وظيفة (`404`)، و`JOB_NOT_FOUND` / `DEPARTMENT_NOT_FOUND` / `PARTY_NOT_FOUND` عند إضافة أو تعديل موظف (`400`)، و`VALIDATION_ERROR` (`400`).
- Audit: الكيانات `Job` و`Employee`.

---

## موديول Crm (العملاء)

| Method | Path | الصلاحية | الوصف |
|---|---|---|---|
| `GET` | `/api/v1/customers` | `customers.view` | قائمة العملاء مع فلاتر: `page`، `pageSize`، `search` (بيانات الشخص) |
| `GET` | `/api/v1/customers/{id}` | `customers.view` | تفاصيل عميل مع بيانات الشخص (الاسم/الجوال/الإيميل/الهوية/نشط؟) |
| `POST` | `/api/v1/customers` | `customers.manage` | تسجيل شخص موجود كعميل: `partyId`، `notes?` (≤500) |
| `PUT` | `/api/v1/customers/{id}` | `customers.manage` | تعديل ملاحظات العميل: `notes?` |

أكواد أخطاء: `CUSTOMER_PARTY_TAKEN` (`409`)، `CUSTOMER_NOT_FOUND` (`404`)، `PARTY_NOT_FOUND` (`400`)، `VALIDATION_ERROR` (`400`). Audit: `Customer`.

---

## موديول Procurement (الموردين)

| Method | Path | الصلاحية | الوصف |
|---|---|---|---|
| `GET` | `/api/v1/suppliers` | `suppliers.view` | قائمة الموردين مع فلاتر: `page`، `pageSize`، `search` (بيانات الشخص)، `isActive` |
| `GET` | `/api/v1/suppliers/{id}` | `suppliers.view` | تفاصيل مورد |
| `POST` | `/api/v1/suppliers` | `suppliers.manage` | تسجيل شخص موجود كمورد: `partyId`، `paymentTermsDays?` (0–3650، افتراضي 0)، `notes?` (≤500)، `isActive?` (افتراضي true) |
| `PUT` | `/api/v1/suppliers/{id}` | `suppliers.manage` | تعديل مورد: `paymentTermsDays?`، `notes?`، `isActive` |

أكواد أخطاء: `SUPPLIER_PARTY_TAKEN` (`409`)، `SUPPLIER_NOT_FOUND` (`404`)، `PARTY_NOT_FOUND` (`400`)، `VALIDATION_ERROR` (`400`). Audit: `Supplier`.

---

## موديول Fleet (الأصول والسائقين والصيانة)

| Method | Path | الصلاحية | الوصف |
|---|---|---|---|
| `GET` | `/api/v1/asset-types` | `assets.view` | قائمة أنواع الأصول مع فلاتر: `isActive`، `departmentId` |
| `POST` | `/api/v1/asset-types` | `assets.manage` | إضافة نوع أصل: `departmentId`، `code` (A-Z/أرقام/_ من 2–20، بيتحول لكابيتال)، `nameAr` (≤80)، `nameEn?` (≤80)، `defaultCapacity?` (0–1000)، `requiresDriver?` (افتراضي true)، `allowsCompanions?` (افتراضي false)، `isActive?` (افتراضي true) |
| `PUT` | `/api/v1/asset-types/{id}` | `assets.manage` | تعديل نوع أصل (نفس الحقول) |
| `GET` | `/api/v1/assets` | `assets.view` | قائمة الأصول مع فلاتر: `page`، `pageSize`، `search` (اسم/رقم تسجيل/رقم مرجعي)، `assetTypeId`، `status` (1–3)، `isOperated`، `departmentId` — مرتبة بـ `displayOrder` |
| `GET` | `/api/v1/assets/{id}` | `assets.view` | تفاصيل أصل مع نوع الأصل واسم القسم |
| `POST` | `/api/v1/assets` | `assets.manage` | إضافة أصل: `assetTypeId`، `name` (≤80)، `registrationNo?` (≤50)، `referenceNo?` (≤50)، `lengthM?`/`widthM?`/`heightM?`/`fuelPerHour?` (0–999,999.99)، `capacity?` (0–32767)، `engineType?` (≤50)، `engineNumber?` (≤50)، `licenseIssuedOn?`، `licenseExpiresOn?`، `operatingFrom?`/`operatingTo?` (وقت `HH:mm:ss` أقل من 24 ساعة)، `displayOrder?` (≥0)، `status?` (افتراضي 1)، `isOperated?` (افتراضي true) |
| `PUT` | `/api/v1/assets/{id}` | `assets.manage` | تعديل أصل: نفس الحقول، و`isOperated` إجبارية في التعديل |
| `GET` | `/api/v1/asset-owners` | `assets.view` | قائمة ملاك الأصول مع فلاتر: `page`، `pageSize`، `search` (بيانات الشخص) |
| `GET` | `/api/v1/asset-owners/{id}` | `assets.view` | تفاصيل مالك أصل مع بيانات الشخص |
| `POST` | `/api/v1/asset-owners` | `assets.manage` | تسجيل شخص موجود كمالك: `partyId`، `notes?` (≤500) |
| `PUT` | `/api/v1/asset-owners/{id}` | `assets.manage` | تعديل ملاحظات مالك الأصل |
| `GET` | `/api/v1/asset-ownerships` | `assets.view` | قائمة حصص الملكية مع فلاتر: `assetId`، `ownerId`، `isActive`، `page`، `pageSize` |
| `GET` | `/api/v1/asset-ownerships/{id}` | `assets.view` | تفاصيل حصة ملكية |
| `POST` | `/api/v1/asset-ownerships` | `assets.manage` | إضافة حصة: `assetId`، `ownerId`، `sharePercent?` (0–100، افتراضي 100)، `contractStartDate?`، `contractEndDate?`، `delegationDate?`، `isActive?` (افتراضي true) |
| `PUT` | `/api/v1/asset-ownerships/{id}` | `assets.manage` | تعديل حصة ملكية: `ownerId`، `sharePercent?`، التواريخ، `isActive?` |
| `GET` | `/api/v1/driver-types` | `drivers.view` | قائمة أنواع السائقين (`LOCAL` / `EXTERNAL` مزروعة) |
| `POST` | `/api/v1/driver-types` | `drivers.manage` | إضافة نوع سائق: `code` (2–20 كابيتال)، `nameAr` (≤50) |
| `PUT` | `/api/v1/driver-types/{id}` | `drivers.manage` | تعديل نوع سائق |
| `GET` | `/api/v1/drivers` | `drivers.view` | قائمة السائقين مع فلاتر: `page`، `pageSize`، `search` (بيانات الشخص)، `driverTypeId`، `isActive` |
| `GET` | `/api/v1/drivers/{id}` | `drivers.view` | تفاصيل سائق مع بيانات الشخص من Platform |
| `POST` | `/api/v1/drivers` | `drivers.manage` | تسجيل شخص موجود كسائق: `partyId`، `driverTypeId`، `employeeId?` (اختياري — لازم يكون موظف لنفس الشخص)، `licenseNo?` (≤50)، `licenseExpiry?`، `commissionPercent?` (0–100، افتراضي 0)، `isActive?` (افتراضي true) |
| `PUT` | `/api/v1/drivers/{id}` | `drivers.manage` | تعديل سائق: النوع، `employeeId?`، الرخصة، نسبة العمولة، `isActive?` |
| `GET` | `/api/v1/drivers/{driverId}/guarantors` | `drivers.view` | قائمة ضامني السائق |
| `POST` | `/api/v1/drivers/{driverId}/guarantors` | `drivers.manage` | إضافة ضامن: `guarantorPartyId`، `relationship?` (≤50) |
| `DELETE` | `/api/v1/drivers/{driverId}/guarantors/{guarantorId}` | `drivers.manage` | حذف ضامن (`204`) |
| `GET` | `/api/v1/assets/{assetId}/drivers` | `drivers.view` | قائمة السائقين المعيّنين على الأصل (الافتراضي أولًا) |
| `POST` | `/api/v1/assets/{assetId}/drivers` | `drivers.manage` | تعيين سائق نشط على أصل: `driverId`، `isDefault?` (افتراضي false؛ لو true بيلغي افتراضية الباقي) |
| `PUT` | `/api/v1/assets/{assetId}/drivers/{driverId}` | `drivers.manage` | تحديد/إلغاء السائق الافتراضي: `isDefault` |
| `DELETE` | `/api/v1/assets/{assetId}/drivers/{driverId}` | `drivers.manage` | إلغاء تعيين سائق عن أصل (`204`) |
| `GET` | `/api/v1/asset-movements` | `assets.view` | سجل حركة الأصول مع فلاتر: `page`، `pageSize`، `assetId`، `direction` (1 خروج / 2 دخول)، `fromUtc`، `toUtc` |
| `GET` | `/api/v1/asset-movements/{id}` | `assets.view` | تفاصيل حركة أصل |
| `POST` | `/api/v1/asset-movements` | `maintenance.manage` | تسجيل حركة: `assetId`، `direction` (1/2)، `movedAt?` (افتراضي الوقت الحالي UTC)، `counterReading?` (≥0)، `personName?` (≤150)، `reason?` (≤250) |
| `GET` | `/api/v1/maintenance-records` | `assets.view` | قائمة الصيانة مع فلاتر: `page`، `pageSize`، `assetId`، `openOnly` |
| `GET` | `/api/v1/maintenance-records/{id}` | `assets.view` | تفاصيل سجل صيانة |
| `POST` | `/api/v1/maintenance-records` | `maintenance.manage` | تسجيل صيانة: `assetId`، `startedOn?` (افتراضي اليوم)، `completedOn?`، `notes?` (≤500) |
| `PUT` | `/api/v1/maintenance-records/{id}` | `maintenance.manage` | تعديل/إغلاق سجل صيانة: `startedOn`، `completedOn?`، `notes?` |

قواعد Fleet:
- **الأبعاد والاستهلاك**: `lengthM`/`widthM`/`heightM`/`fuelPerHour` بين 0 و999,999.99 وتتقرب لرقمين عشريين، و`capacity` بين 0 و32767. `licenseExpiresOn` لا يسبق `licenseIssuedOn`، ووقت التشغيل لازم يكون خلال اليوم (`00:00`–`23:59:59`).
- **رقم التسجيل**: فريد على مستوى الأصول (`409 ASSET_REGISTRATION_TAKEN`) لو مش فاضي.
- **الملاك**: الشخص الواحد يتسجل كمالك مرة واحدة (`409 ASSET_OWNER_PARTY_TAKEN`).
- **حصص الملكية**: `sharePercent` 0–100، `contractEndDate` لا يسبق `contractStartDate`، وممنوع تكرار نفس (الأصل + المالك + تاريخ بداية العقد) (`409 OWNERSHIP_DUPLICATE`)، ومجموع الحصص **النشطة** لنفس الأصل لا يتجاوز 100% (`400 VALIDATION_ERROR`). الحصة غير النشطة مش بتتحسب في المجموع.
- **السائقون**: الشخص الواحد يتسجل كسائق مرة واحدة (`409 DRIVER_PARTY_TAKEN`)، ونسبة العمولة 0–100. لو اتبعت `employeeId` لازم يكون موجود (`400 EMPLOYEE_NOT_FOUND`) ويكون لنفس شخص السائق (`400 DRIVER_EMPLOYEE_MISMATCH`) — بيتحقق عن طريق `IHrDirectory` من موديول Hr.
- **الضامنون**: ممنوع الشخص يكون ضامن لنفسه (`400 GUARANTOR_IS_DRIVER`)، وممنوع تكرار نفس الضامن لنفس السائق (`409 GUARANTOR_TAKEN`).
- **تعيين السائقين**: لازم الأصل والسائق يكونوا موجودين، والسائق يكون نشط (`400 DRIVER_INACTIVE`)، وممنوع تعيين نفس السائق على نفس الأصل مرتين (`409 ASSET_DRIVER_TAKEN`). تعيين سائق كافتراضي بيشيل الافتراضية من الباقي.
- **الحركة والصيانة**: `direction` لازم 1 أو 2؛ تواريخ الصيانة والحركة بين 1900 و2200، و`completedOn` لا يسبق `startedOn`، و`isOpen` = لسه مفيش `completedOn`. `recordedBy` و`createdBy` بيتسجلوا تلقائيًا من المستخدم الحالي.

أكواد أخطاء Fleet:
- `409`: `ASSET_TYPE_CODE_TAKEN`، `ASSET_REGISTRATION_TAKEN`، `ASSET_OWNER_PARTY_TAKEN`، `OWNERSHIP_DUPLICATE`، `DRIVER_TYPE_CODE_TAKEN`، `DRIVER_PARTY_TAKEN`، `GUARANTOR_TAKEN`، `ASSET_DRIVER_TAKEN`.
- `404`: `ASSET_TYPE_NOT_FOUND`، `ASSET_NOT_FOUND`، `ASSET_OWNER_NOT_FOUND`، `OWNERSHIP_NOT_FOUND`، `DRIVER_TYPE_NOT_FOUND`، `DRIVER_NOT_FOUND`، `GUARANTOR_NOT_FOUND`، `ASSET_DRIVER_NOT_FOUND`، `MOVEMENT_NOT_FOUND`، `MAINTENANCE_NOT_FOUND`.
- `400`: `DEPARTMENT_NOT_FOUND` (في أنواع الأصول)، `PARTY_NOT_FOUND`، `ASSET_TYPE_NOT_FOUND` (عند إضافة/تعديل أصل)، `ASSET_OWNER_NOT_FOUND`، `DRIVER_TYPE_NOT_FOUND` (عند إضافة/تعديل سائق)، `EMPLOYEE_NOT_FOUND`، `DRIVER_EMPLOYEE_MISMATCH`، `GUARANTOR_IS_DRIVER`، `DRIVER_INACTIVE`، `ASSET_NOT_FOUND` (في الحركة/الصيانة/الحصص)، `VALIDATION_ERROR`.

Audit Entities: `AssetType`، `Asset`، `AssetOwner`، `AssetOwnership`، `DriverType`، `Driver`، `DriverGuarantor`، `AssetDriver`، `AssetMovement`، `MaintenanceRecord`.

> **التكامل بين الموديولات:** Hr / Crm / Procurement / Fleet لا تقرأ جدول `core.Parties` أو `core.Departments` مباشرة من الكود؛ بتستخدم `IPlatformDirectory` المعرّف في `Marina.Modules.Platform.Contracts` والمنفّذ في موديول Platform. وFleet بيستخدم كمان `IHrDirectory` (في `Marina.Modules.Hr.Contracts`) للتحقق من ربط السائق بموظف. وكمان `EndpointResults` (تحويل `Error` لـ Problem Details + استخراج `sub`) و`PermissionPolicies` و`AuditActions`/`IAuditLogWriter` مشتركة في `BuildingBlocks`.

---

## الإعدادات (`src/Marina.Api/appsettings.json`)

```jsonc
{
  "Database": {
    "Server": ".",                       // اسم/عنوان SQL Server (أو .\SQLEXPRESS)
    "Authentication": "Windows",         // "Windows" أو "SqlLogin"
    "UserId": "",                        // لـ SqlLogin فقط
    "Password": "",                      // لـ SqlLogin فقط
    "TrustServerCertificate": true,
    "Encrypt": true,
    "CatalogDatabase": "MarinaCatalog",
    "TenantDatabasePattern": "Marina_{0}", // allulua => Marina_allulua
    "CommandTimeoutSeconds": 60
  },
  "Provisioning": {
    "Enabled": true,                     // تعطيل الإنشاء التلقائي تمامًا
    "RunOnStartup": true,
    "DefaultTenant": {
      "Code": "allulua",
      "NameAr": "مرسى اللؤلؤة",
      "NameEn": "Marsa Al-Lulua",
      "TimeZoneId": "Asia/Riyadh"
    },
    "Admin": {
      "UserName": "admin",
      "Password": "Admin@12345",
      "FullNameAr": "مدير النظام"
    }
  },
  "Tenancy": { "AllowDefaultFallback": true },
  "Jwt": {
    "Issuer": "MarinaERP",
    "Audience": "MarinaERP.Clients",
    "SigningKey": "gQ8vN2xT7mK4pR9sW1yB6cF3hJ5uL0zA-eD2rV8nM4qX7tP1", // مفتاح تطوير فقط — غيّره في الإنتاج
    "AccessTokenMinutes": 15,
    "RefreshTokenDays": 7,
    "MaxFailedAttempts": 5,
    "LockoutMinutes": 15
  },
  "DataProtection": { "KeysPath": "App_Data/keys" }
}
```

- **SQL Login:** غيّر `Authentication` إلى `SqlLogin` واملأ `UserId` و`Password`.
- **JWT:** في الإنتاج لازم تغيّر `Jwt:SigningKey` (على الأقل 32 بايت) عن طريق Env var `Jwt__SigningKey` — التطبيق يرفض يبدأ لو المفتاح ناقص أو قصير.
- **SQL Express:** `"Server": ".\\SQLEXPRESS"`.
- **سيرفر تاني:** لمستخدم SQL لازم صلاحية `CREATE DATABASE` (أو أن تكون القواعد موجودة مسبقًا ويكتفي بالـ migrations).
- **الكتالوج والمفاتيح:** نص اتصال المستأجر متخزن مشفّر في `catalog.Tenants.ConnectionStringEncrypted` عن طريق ASP.NET Data Protection. مفاتيح التشفير في `App_Data/keys` — **لازم** تتعملها نسخة احتياطية مع قاعدة الكتالوج، وإلا نصوص الاتصال تبقى غير قابلة للفك.

### إعادة إنشاء كل حاجة من الصفر

```sql
USE master;
IF DB_ID('Marina_allulua') IS NOT NULL
BEGIN
    ALTER DATABASE Marina_allulua SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE Marina_allulua;
END
IF DB_ID('MarinaCatalog') IS NOT NULL
BEGIN
    ALTER DATABASE MarinaCatalog SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE MarinaCatalog;
END
```

ثم شغّل المشروع تاني. (لو مسحت `MarinaCatalog` بس، سجّل المستأجر من جديد؛ لو مسحت قاعدة المستأجر بس سيتم إنشاؤها وإعادة زراعتها.)

---

## هيكل المشروع

```text
Marina.sln
├─ Directory.Build.props        # net10.0، Nullable، TreatWarningsAsErrors
├─ Directory.Packages.props     # إدارة مركزية لإصدارات الحزم
├─ db/
│  ├─ catalog/V001__Catalog.sql # قاعدة الكتالوج المشتركة
│  └─ tenant/V001..V013*.sql    # سكيما المستأجر + البيانات الأساسية (مدمجة داخل Marina.Infrastructure)
├─ src/
│  ├─ Marina.Api/               # Composition Root: Program.cs + appsettings
│  ├─ BuildingBlocks/
│  │  ├─ Marina.SharedKernel/           # Result, Error, Entity, IClock, MoneyMath
│  │  ├─ Marina.Application.Abstractions/# ICommand/IQuery/Handlers, IUnitOfWork, IDbConnectionFactory, ITenantContext, IAuditLogWriter, AuditActions, PermissionPolicies, EndpointResults
│  │  └─ Marina.Infrastructure/         # Dapper UoW, Dispatcher, Tenancy middleware, Provisioner, DbUp, Health, SqlAuditLogWriter
│  └─ Modules/
│     ├─ Identity/   # المصادقة الكاملة: Login/JWT/Refresh Tokens/Permissions/AuditLog + إدارة المستخدمين والأدوار والاستثناءات + AdminUserSeeder
│     ├─ Platform/   # الأقسام + الأشخاص + المستندات + أنواع المستندات + فئات الضريبة + إعدادات الشركة + IPlatformDirectory
│     ├─ Hr/         # الوظائف + الموظفين (رواتب وبدلات وتاريخ تعيين/انتهاء)
│     ├─ Crm/        # العملاء
│     ├─ Procurement/# الموردين
│     ├─ Fleet/      # أنواع الأصول + الأصول + الملاك + حصص الملكية + أنواع السائقين + السائقين + الضامنين + ربط السائقين بالأصول + الحركات + الصيانة
│     └─ Pricing, Operations, Finance, Reporting  # هياكل جاهزة للتنفيذ
└─ tests/ (لم تُنشأ بعد)
```

---

## قاعدة البيانات

- **قاعدة الكتالوج:** `catalog.Tenants`, `catalog.TenantFeatures` (+ جدول `dbo.SchemaVersions` الخاص بـ DbUp).
- **قاعدة المستأجر:** 55 جدول الأصلية من `marina_core.dbml` + 9 جداول إضافية من الخطة والمراجعة:
  - `core.DocumentSequences` (ترقيم بلا فجوات بـ `UPDLOCK`)
  - `core.OutboxMessages`
  - `core.TenantSettings`
  - `core.IdempotencyKeys`
  - `sec.RefreshTokens` + عمود `sec.Users.TokenVersion`
  - `fin.OwnerPayouts` / `fin.OwnerPayoutLines`
  - `fin.CommissionPayouts` / `fin.CommissionPayoutLines`
- إضافات على الجداول الأصلية: أعمدة عكس القيود في `CommissionLedger`/`RevenueShareLedger`، ربط `MoneyTransactions.ProviderSettlementId`، و`RowVer` على 25 جدول إضافي قابل للتعديل.
- **155 Foreign Key** و **36 CHECK constraint** و **5 Views** للتقارير (`fin.vw_AccountBalances`, `fin.vw_OutstandingInvoices`, `fin.vw_OwnerBalances`, `ops.vw_Assets`, `ops.vw_ActiveMooringContracts`).

### البيانات المزروعة لكل مستأجر (V013)

الأقسام `BOATS`/`JETSKI`، فئات الضريبة `S/Z/E`، أنواع المستندات، الوظائف، أنواع السائقين، الأدوار (`Admin`, `Supervisor`, `Cashier`, `Accountant`)، 47 صلاحية، طرق الدفع (`CASH`, `CARD`, `TRANSFER`, `TAMARA`)، تصنيفات المصروفات، مصادر الحجز، المدد (30/60/90/120 دقيقة)، تصنيفات الخدمات، تسلسلات المستندات، إعدادات المستأجر، وحسابان ماليان افتراضيان.

---

## إضافة Migration جديدة

1. أضف ملف في `db/tenant/` بالترتيب التالي، مثال: `V014__AddSomething.sql`.
2. استخدم أسلوب **Expand then Contract** (متوافق مع نسخة التطبيق القديمة).
3. اعمل Build — الملف بيتضمن تلقائيًا كـ Embedded Resource، وبيتنفذ عند أول تشغيل.

> ملاحظة: سكريبتات المستأجر بتتنفذ داخل Transaction لكل ملف (`WithTransactionPerScript`)، فلو سكريبت فشل بيتعمله Rollback بالكامل ومش هيتسجل في `SchemaVersions`. (في SQL Server استخدم Batches منفصلة بـ `GO` عند إضافة عمود ثم استخدامه في CHECK/FK في نفس السكريبت.)

---

## الحالة الحالية والخطوات التالية

**جاهز الآن:**
- التأسيس الكامل، الـ Tenancy، الإنشاء التلقائي للقواعد، الـ Migrations، الـ Seeds، الأدمن الأول، Health checks، OpenAPI/Scalar (مع Authorize).
- **المصادقة (Identity):** Login/Logout + JWT + Refresh Tokens (Rotation + كشف إعادة الاستخدام) + قفل الحساب + Permission pipeline + MustChangePassword + AuditLog + `GET /api/v1/auth/me` + `POST /api/v1/auth/change-password`.
- **إدارة الهوية (Identity Management):** إدارة المستخدمين (عرض/إضافة/تعديل/تعطيل/إعادة تعيين الباسورد) والأدوار والصلاحيات (47 صلاحية) + استثناءات الصلاحيات لكل مستخدم (منح/منع — المنع يفوز) + عارض سجل المراجعة `GET /api/v1/identity/audit-logs` (فلاتر + ترقيم صفحات) + تحقق فوري من الجلسة (`SessionValidationMiddleware`) يقطع التوكنات الملغاة/القديمة في نفس اللحظة، مع حماية `LAST_ADMIN` و`CANNOT_DEACTIVATE_SELF` وإلغاء الجلسات عند التعطيل أو إعادة تعيين الباسورد.
- **Platform:** إدارة الأقسام (`BOATS`/`JETSKI` + CRUD)، الأشخاص (أفراد/شركات مع الهوية والتواصل والإيقاف بدل الحذف)، المستندات (جهة واحدة فقط + تحقق من نوع المستند وتاريخ الانتهاء وSHA-256 + حذف)، أنواع المستندات، فئات الضريبة، وإعدادات الشركة — مع صلاحيات `parties.view/manage` و`documents.view/manage` و`settings.manage` وتسجيل كل التعديلات في `sec.AuditLog`.
- **Hr:** الوظائف (CRUD) والموظفين (تعيين شخص موجود، قسم، راتب أساسي + سكن + انتقال، إجمالي تلقائي، تاريخ تعيين/انتهاء خدمة، الإيقاف الضمني عند وجود تاريخ انتهاء) — صلاحيات `employees.view/manage`.
- **Crm:** العملاء مع البحث وترقيم الصفحات — صلاحيات `customers.view/manage`.
- **Procurement:** الموردين مع أيام السداد والتفعيل/الإيقاف — صلاحيات `suppliers.view/manage`.
- **Fleet:** أنواع الأصول والأصول (بيانات القوارب/اليخوت/الدباب بالأبعاد والسعة والمحرك والترخيص ومواعيد التشغيل)، ملاك الأصول، حصص الملكية (بحد أقصى 100% للحصص النشطة ومنع التداخل)، أنواع السائقين والسائقين (مع ربط اختياري بموظف)، ضامني السائقين، تعيين السائقين للأصول مع سائق افتراضي، سجل الحركات (خروج/دخول + قراءة العداد)، وسجلات الصيانة — صلاحيات `assets.view/manage` و`drivers.view/manage` و`maintenance.manage`، وتسجيلات كاملة في `sec.AuditLog`.

**المراحل القادمة:**
1. إدارة المستأجرين (إنشاء/إيقاف/ترقية Schema لكل المستأجرين) على مستوى قاعدة الكتالوج.
2. موديول Pricing (المدد، قوائم الأسعار، قواعد العمولة، حصص الملاك، الخدمات، برامج الخصومات).
3. موديول Operations (`Bookings`/`Tickets`/`TicketCompanions`/`Rentals`/`MooringContracts`) ثم Finance (الفواتير والمدفوعات والمصروفات والقيود) ثم Reporting.
4. Department scope (فلترة حسب `sec.UserDepartments`) وإضافة `DepartmentId` لجداول الحركة عند تنفيذ Operations.
5. مشروع اختبارات (Unit + Integration + Architecture tests) — بما فيها اختبار يمنع أي موديول من الاستعلام المباشر على جداول موديول تاني.
