---
inclusion: always
---

# Marsa Client — قواعد مشروع Blazor WASM

## المعمارية
- التقسيم: **Feature-First** — كل Feature مجلد مستقل بـ `Models/Services/Components/Pages`.
- الـ **Pages** هي Smart Components: تستدعي الـ Service وتمرر البيانات للـ Dumb Components.
- الـ **Shared/Components** هي Dumb Components: تستقبل فقط عبر `[Parameter]` ولا تعرف شيئاً عن HTTP.

## قواعد صارمة
1. **ممنوع** استدعاء `HttpClient` مباشرة داخل أي Component أو Page — استخدم `IApiClient` فقط.
2. **ممنوع** استدعاء `IApiClient` داخل `Shared/Components` — الـ Dumb Components لا تتصل بالـ API.
3. **ممنوع** استخدام `AutoMapper` — الـ Mapping يدوي أو عبر Dapper Projections.
4. كل namespace يبدأ بـ `Marsa.Client.*`.
5. الـ CSS isolation بـ `.razor.css` أو Tailwind classes فقط — لا inline styles.

## Design System
- الـ Design System: **Maritime Obsidian** — ألوان وخطوط موثقة في `maritime_obsidian/DESIGN.md`.
- الـ Colors: Tailwind custom tokens (surface, tertiary, primary…) كما في `index.html`.
- الخطوط: Inter للـ UI العام، Cairo للعربي، JetBrains Mono للأرقام والبيانات.
- الاتجاه: RTL عربي `dir="rtl"` افتراضي.

## نمط بناء Feature جديدة
```
Features/<FeatureName>/
  Models/   → DTOs و Requests
  Services/ → <Feature>Service(IApiClient) — استدعاء API فقط
  Pages/    → Smart Page: تستدعي Service + تعرض Shared Components
  Components/ → Dumb Components خاصة بالـ Feature (اختياري)
```

## Shared Components المتاحة
- `<DataTable TItem>` — جدول بيانات مع Pagination وLoading وEmpty states
- `<Modal>` — Modal dialog قابل للاستخدام عبر `IsOpen` parameter
- `<StatusBadge>` — Badge ملون بـ variants: active, warning, error, info, default
- `<KpiCard>` — بطاقة KPI مع Icon وTrend
- `<PageHeader>` — header الصفحة مع Title وIcon وActions slot
- `<AlertBanner>` — رسالة تنبيه قابلة للإغلاق
- `<LoadingSpinner>` — spinner أثناء التحميل
- `<EmptyState>` — حالة فراغ البيانات
- `<NavItem>` — عنصر Sidebar مع active state

## Result Pattern
- كل API call يرجع `ApiResult<T>` — دائماً تحقق من `result.IsSuccess` قبل استخدام `result.Value`.
- الأخطاء تُعرض عبر `<AlertBanner>` وليس exceptions مرمية.
