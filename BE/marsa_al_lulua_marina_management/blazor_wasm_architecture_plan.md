# خطة معمارية Blazor WebAssembly النظيفة (Feature-First + API + Kiro)

الهدف من الخطة دي إننا نطلع مشروع **Blazor WebAssembly** مربوط بـ **API** بأعلى درجات النظافة، وقابلية الصيانة، وإعادة الاستخدام. الفكرة الأساسية هي فصل **المعمارية والمنطق** عن **واجهة المستخدم (UI)**، واستغلال قواعد **Kiro** عشان الكود يفضل محافظ على نفس المستوى مع الوقت.

---

## 1. تقسيم المجلدات (Feature-First + Clean Layers)

بدل التقسيم التقليدي اللي بيجمع كل الـ Pages في مكان وكل الـ Services في مكان، بنقسم المشروع بالـ **Features** مع طبقات مشتركة واضحة:

```text
src/
└── Client.WebAssembly/
    ├── Core/                     # مفاهيم مشتركة ومجردة
    │   ├── Abstractions/           # Interfaces (مثل IApiClient, ITokenProvider)
    │   ├── Exceptions/             # ApiException, ValidationProblemDetails
    │   └── Models/                 # PagedResult<T>, Result<T>, ApiError
    │
    ├── Infrastructure/           # تفاصيل التنفيذ والربط مع الـ API
    │   ├── Http/                   # DelegatingHandlers (Auth, Retry, CorrelationId)
    │   ├── ApiClients/             # Typed HttpClients أو Refit/NSwag clients
    │   └── Storage/                # Local/Session storage wrappers
    │
    ├── Shared/                   # Design System وكومبوننتات عامة مستقلة
    │   ├── Components/             # DataTable, Modal, ConfirmDialog, EmptyState
    │   ├── Layouts/                # MainLayout, AuthLayout
    │   └── Styles/                 # CSS Isolation (.razor.css) + Design Tokens
    │
    ├── Features/                 # كل موديول مستقل بذاته
    │   ├── Orders/
    │   │   ├── Models/             # DTOs, Request/Response, ViewModels
    │   │   ├── Services/           # IOrdersService, OrdersApiService
    │   │   ├── State/              # OrdersStore / State container (لو محتاج)
    │   │   ├── Components/         # OrderCard, OrderFilterBar (خاصة بالـ Feature)
    │   │   └── Pages/              # OrdersPage.razor (Orchestrator فقط)
    │   └── Invoices/
    │
    └── Program.cs
```

---

## 2. فصل الكومبوننتات (Smart vs. Dumb Components)

عشان كل كومبوننت يكون مستقل وقابل لإعادة الاستخدام فعلاً:

* **Presentational / Dumb Components** (في `Shared/Components` أو `Features/*/Components`):
  * لا تعرف أي شيء عن `HttpClient` ولا عن الـ API.
  * تستقبل البيانات عبر `[Parameter]` وتُبلغ الأب بالأحداث عبر `EventCallback<T>`.
  * لها ستايل معزول بـ `.razor.css` أو مبني على Design Tokens ثابتة.
* **Page / Smart Components** (في `Pages/`):
  * هي المسؤولة عن استدعاء الـ Service أو الـ State.
  * تتعامل مع حالات `Loading / Error / Empty`.
  * تمرر البيانات للـ Dumb Components.
* **تنظيم الكود (Code-Behind):**
  * استخدم `.razor.cs` (`partial class`) لما المنطق يكبر، وخلي ملف الـ `.razor` نظيف ومخصص للـ Markup فقط.

---

## 3. تقسيم الربط مع الـ API والكود

* **عقد موحد للـ API (Contracts):**
  * حط الـ DTOs/Contracts في مشروع مشترك (مثلاً `Shared.Contracts`) لو الـ Backend والـ Frontend في نفس الـ Solution.
  * أو ولّدها تلقائياً من OpenAPI/Swagger عشان الربط ميكسرش.
* **Typed Clients + DelegatingHandlers:**
  * استخدم `HttpClientFactory` مع `DelegatingHandler` للـ Auth Token، والـ Refresh/401 handling، ومعالجة الأخطاء في مكان واحد بدل تكرار `try/catch` جوه كل صفحة.
* **Result / Error Model موحد:**
  * ارجع نموذج موحد للأخطاء (Validation errors + TraceId) عشان الـ UI يعرف يعرض رسالة واضحة من غير ما يعتمد على نصوص عشوائية.
* **إدارة الحالة (State Management):**
  * في WASM، تجنب تكديس كل حاجة في `CascadingValue` عام.
  * استخدم Scoped State/Store لكل Feature محتاجة مشاركة بيانات بين كذا كومبوننت، واعمل `Dispose` صح لأي اشتراكات أو `CancellationTokenSource`.

---

## 4. قواعد العمل مع Kiro

عشان **Kiro** يساعدك تحافظ على نظافة المشروع ومايطلعش كود سايح على بعضه:

1. **ثبّت قواعد المشروع في Steering / Rules:**
   * ممنوع استدعاء `HttpClient` داخل `Shared/Components` أو أي Dumb Component.
   * إلزامية استخدام CSS isolation أو Design Tokens.
   * توحيد تسمية الـ DTOs، والـ Services، والـ Interfaces.
2. **اشتغل بـ Spec-Driven Tasks:**
   * قسّم أي شاشة لـ 3 خطوات صغيرة:
     1. Contracts & API Service.
     2. Dumb Components (UI فقط).
     3. Page Integration + Loading/Error/Empty States.
3. **اطلب مراجعة حدودية (Boundary Check):**
   * بعد أي توليد كود، اطلب من Kiro يراجع لو في تسريب لـ API models جوه كومبوننت عام أو تكرار في معالجة الأخطاء.
4. **ملاحظات الأداء في WASM:**
   * راقب حجم الـ Render tree.
   * استخدم `@key` في القوائم.
   * تجنب الـ `StateHasChanged()` الزايدة.

---

## 5. خطوة عملية تبدأ بيها

1. حط قواعد المشروع الأساسية دي في ملف Steering لـ Kiro.
2. ابني أول **Feature** كاملة (مثلاً: شاشة قائمة + فلتر + Modal تأكيد) عشان تبقى **Reference Template** تمشي عليه باقي الشاشات بنفس الأسلوب.