# خطة تطوير نظام ERP - Blazor Web App

## الوضع الحالي

المشروع تم تحويله وترقيته بالكامل إلى بنية **Blazor Web App** الجديدة على **.NET 10** مع دعم **Per-page/component Render Modes** (Server + WebAssembly). تم الحفاظ على فصل الـ API لضمان بنية نظيفة (Clean Architecture) وفصل الاهتمامات.

---

## 🎯 رؤية المشروع وأهدافه

### الرؤية
بناء نظام ERP عربي متكامل يعمل باستخدام تقنية **Blazor Web App** (صفحات السيرفر السريعة والمباشرة، مع صفحات عميل WebAssembly للأقسام التي تتطلب العمل دون اتصال مثل POS)، مع واجهة API خلفية آمنة، مصمم خصيصاً للشركات الصغيرة والمتوسطة.

### الأهداف الرئيسية
1. **نظام محاسبي كامل** يدعم القيد المزدوج (Double-Entry Bookkeeping)
2. **إدارة المبيعات والمشتريات** مع دورة مستندية كاملة
3. **إدارة المخزون** مع تتبع الحركات
4. **إدارة العملاء والموردين** (CRM مبسط)
5. **إدارة الموارد البشرية** والرواتب
6. **التقارير المالية** التلقائية
7. **نظام صلاحيات متقدم** (Role-based + Claims-based)
8. **دعم اللغة العربية** بالكامل مع RTL
9. **واجهة مستخدم حديثة وجذابة** (Premium Design)

---

## 🏗️ الهيكلية المعمارية (Clean Architecture + Blazor Web App)

### هيكل الحل (Solution Structure)

```
ERPSystem/
├── AllProjects.slnx                  # ملف الحل الجديد
│
├── ERPSystem.API/                    # بوابة الـ API الخلفية (ASP.NET Core Web API)
│   ├── Controllers/
│   ├── Security/
│   └── Program.cs
│
├── ERPSystem.Server/                 # [جديد] مستضيف Blazor (Blazor Server Host + SSR)
│   ├── Components/
│   │   ├── App.razor                  # HTML entry point مع تحديد Render Modes
│   │   ├── Routes.razor               # Router المطور لقراءة المكونات المشتركة
│   │   ├── Layout/                    # التخطيطات المشتركة (MainLayout, NavMenu, etc.)
│   │   └── Pages/                     # صفحات السيرفر (لوحة التحكم، المحاسبة، المخازن، إلخ)
│   ├── Services/                      # خدمات السيرفر التي يمكنها الاتصال بالـ Application مباشرة
│   ├── wwwroot/
│   └── Program.cs
│
├── ERPSystem.Client/                 # [محوّل] صفحات ومكونات العميل (Blazor WebAssembly)
│   ├── Pages/
│   │   └── POS/                       # موديول نقطة البيع (يعمل بـ Offline Mode)
│   ├── Layout/
│   │   └── PosLayout.razor            # التخطيط الخاص بنقطة البيع
│   ├── Services/                      # خدمات العميل (IndexedDB, Hardware API, etc.)
│   └── wwwroot/                       # ملفات JS العامة، الـ CSS المشترك والـ favicon
│
├── ERPSystem.Domain/                 # طبقة النطاق (Entities, Enums)
├── ERPSystem.Application/            # طبقة التطبيق (CQRS, MediatR, DTOs)
└── ERPSystem.Infrastructure/         # طبقة البنية التحتية (EF Core, SQL Server)
```

### مخطط الطبقات بعد التحويل

```mermaid
graph TB
    subgraph Server["🖥️ Blazor Server Host"]
        PagesServer[Server Pages / SSR]
        Layouts[Layouts & Routes]
    end

    subgraph Client["⚡ Blazor WASM Client"]
        PagesClient[POS Pages / Offline]
        PosServices[POS Services & DB]
    end
    
    subgraph API["🔌 Web API Backend"]
        Controllers[API Controllers]
        Auth[JWT Auth & Security]
    end
    
    subgraph Core["📋 Core Application & Domain"]
        Commands[Commands / Handlers]
        Queries[Queries / Handlers]
        Entities[Domain Entities]
    end
    
    PagesServer -->|إدخال مباشر / MediatR| Core
    PagesClient -->|HTTP / JSON| API
    Controllers -->|CQRS Commands & Queries| Core
```

---

## 📦 تقسيم الموديولات (Modules)

| # | الموديول | وضع التشغيل (Render Mode) | الوصف | الأولوية |
|---|---------|---------------------------|-------|---------|
| 1 | **المحاسبة (Accounting)** | `InteractiveServer` | دليل الحسابات، القيود، دفتر الأستاذ، ميزان المراجعة | 🔴 عالية |
| 2 | **المخازن (Inventory)** | `InteractiveServer` | المنتجات، المستودعات، الحركات والمخزون | 🔴 عالية |
| 3 | **المبيعات والمشتريات** | `InteractiveServer` | الفواتير وعروض الأسعار وأوامر المشتريات | 🟡 متوسطة |
| 4 | **نقطة البيع (POS)** | `InteractiveWebAssembly` | العمل دون اتصال، طباعة الفواتير، ودعم الأجهزة | 🔴 عالية |
| 5 | **الموارد البشرية (HR)** | `InteractiveServer` | الموظفين، الرواتب، الإجازات | 🟢 منخفضة |
| 6 | **الإعدادات والمصادقة** | `InteractiveServer` | إدارة الصلاحيات والمستخدمين وإعدادات الفروع | 🔴 عالية |

---

## ⚙️ التقنيات والحزم المستخدمة

| التقنية | الغرض |
|---------|-------|
| **.NET 10** | الإطار الأساسي المشترك |
| **Blazor Web App** | إطار عرض واجهة المستخدم الجديد (دعم Server + WASM) |
| **ASP.NET Core Web API** | بوابة خلفية مستقلة ونظيفة للخدمات والتكامل |
| **Entity Framework Core 10** | الوصول لقاعدة البيانات وعمل الـ Migrations |
| **SQL Server** | قاعدة البيانات الأساسية للنظام |
| **IndexedDB** | قاعدة البيانات المحلية لـ POS للعمل دون اتصال |
| **MediatR** | نمط CQRS للربط بين الواجهة وقاعدة البيانات |
| **MudBlazor** | مكتبة التصميم وواجهات المستخدم العصرية |
| **ASP.NET Core Identity + JWT** | المصادقة والتفويض المشترك |


## 🔍 المرحلة الأولى: موديول المحاسبة (Accounting Module)

> [!IMPORTANT]
> هذا هو الموديول الأول والأهم. سنبني عليه البنية الأساسية الكاملة للمشروع (Solution Structure, API, Database, Auth).

### 1. البنية الأساسية للمشروع (Foundation)

#### [NEW] ERPSystem.Domain (Class Library)
- **Common/**: `BaseEntity`, `AuditableEntity`, `ISoftDeletable`
- **Accounting/Entities/**:
  - `Account` - الحساب (رقم، اسم، نوع، حساب أب، مستوى، نشط)
  - `AccountType` - enum (Assets, Liabilities, Equity, Revenue, Expenses)
  - `JournalEntry` - القيد المحاسبي (رقم، تاريخ، وصف، حالة، مرجع)
  - `JournalEntryLine` - سطر القيد (حساب، مدين، دائن، وصف)
  - `FiscalYear` - السنة المالية
  - `FiscalPeriod` - الفترة المالية

#### [NEW] ERPSystem.Application (Class Library)
- **Accounting/Accounts/**:
  - `CreateAccountCommand` + Handler
  - `UpdateAccountCommand` + Handler
  - `DeleteAccountCommand` + Handler
  - `GetAccountsQuery` + Handler (شجرة الحسابات)
  - `GetAccountByIdQuery` + Handler
- **Accounting/JournalEntries/**:
  - `CreateJournalEntryCommand` + Handler (مع التحقق من توازن القيد)
  - `PostJournalEntryCommand` + Handler (ترحيل القيد)
  - `GetJournalEntriesQuery` + Handler
  - `GetJournalEntryByIdQuery` + Handler
- **Accounting/Reports/**:
  - `GetTrialBalanceQuery` + Handler
  - `GetAccountStatementQuery` + Handler (كشف حساب)
  - `GetGeneralLedgerQuery` + Handler

#### [NEW] ERPSystem.Infrastructure (Class Library)
- `ERPDbContext` مع تكوينات EF Core
- `AccountConfiguration` - Fluent API للحسابات
- `JournalEntryConfiguration` - Fluent API للقيود
- Repository implementations
- Seed data للحسابات الافتراضية

#### [NEW] ERPSystem.API (ASP.NET Core Web API)
- `AccountsController` - CRUD للحسابات
- `JournalEntriesController` - CRUD والترحيل للقيود
- `ReportsController` - ميزان المراجعة وكشوف الحسابات
- Authentication/Authorization middleware
- CORS configuration للـ Blazor Client (لم يعد مطلوباً محلياً بفضل دمج الصفحات في Server)

#### [MODIFY] توزيع الصفحات والـ Layout (بين Server و Client)
- **`ERPSystem.Server` (صفحات السيرفر المباشرة):**
  - تصميم الـ Layout الرئيسي (`MainLayout.razor` مع sidebar) والتنقل الفوري.
  - صفحة لوحة التحكم الرئيسية (`Home.razor`).
  - صفحات المحاسبة وإدارتها:
    - `ChartOfAccounts.razor` - شجرة دليل الحسابات (عرض شجري تفاعلي).
    - `JournalEntries.razor` - قائمة القيود مع فلترة وبحث.
    - `JournalEntryForm.razor` - نموذج إضافة قيد.
    - `AccountStatement.razor` - كشف حساب.
- **`ERPSystem.Client` (صفحات العميل WebAssembly):**
  - الإبقاء على موديول نقطة البيع (POS) وتخطيطه الخاص ليعمل بكفاءة دون اتصال (Offline).

### 2. نموذج قاعدة البيانات (Database Schema)

```mermaid
erDiagram
    Account ||--o{ Account : "parent"
    Account ||--o{ JournalEntryLine : "has"
    JournalEntry ||--|{ JournalEntryLine : "contains"
    FiscalYear ||--|{ FiscalPeriod : "contains"
    JournalEntry }o--|| FiscalPeriod : "belongs to"

    Account {
        int Id PK
        string AccountCode UK
        string AccountNameAr
        string AccountNameEn
        int AccountType
        int AccountNature
        int ParentAccountId FK
        int Level
        bool IsActive
        bool IsSummary
        decimal OpeningBalance
        datetime CreatedAt
        datetime UpdatedAt
    }

    Currency {
        int Id PK
        string Code UK "e.g., USD, SAR"
        string NameAr
        string NameEn
        decimal ExchangeRate
        bool IsBaseCurrency
    }

    JournalEntry {
        int Id PK
        string EntryNumber UK
        datetime EntryDate
        string Description
        string Reference
        int Status
        int FiscalPeriodId FK
        int CurrencyId FK
        decimal ExchangeRate
        string CreatedBy
        datetime CreatedAt
        datetime PostedAt
    }

    JournalEntryLine {
        int Id PK
        int JournalEntryId FK
        int AccountId FK
        decimal DebitAmount
        decimal CreditAmount
        string Description
        int LineOrder
    }

    FiscalYear {
        int Id PK
        string YearName
        datetime StartDate
        datetime EndDate
        bool IsClosed
    }

    FiscalPeriod {
        int Id PK
        int FiscalYearId FK
        string PeriodName
        int PeriodNumber
        datetime StartDate
        datetime EndDate
        bool IsClosed
    }
```

### 3. قواعد العمل الأساسية (Business Rules)

- ✅ **توازن القيد**: مجموع المدين = مجموع الدائن (إلزامي قبل الحفظ) بالعملة الأساسية (Base Currency).
- ✅ **لا يمكن الترحيل على حساب إجمالي** (IsSummary = true)
- ✅ **لا يمكن حذف حساب له حركات**
- ✅ **لا يمكن تعديل قيد مرحّل** (Status = Posted)
- ✅ **رقم القيد تلقائي ومتسلسل**
- ✅ **لا يمكن الترحيل في فترة مالية مغلقة**
- ✅ **طبيعة الحساب**: أصول ومصروفات = مدين، خصوم وإيرادات وحقوق ملكية = دائن
- ✅ **الترقيم**: ترقيم حر للحسابات، ولكن مع الالتزام بالقواعد المحاسبية (مثل الحسابات الرئيسية).
- ✅ **العملات**: دعم تعدد العملات مع تحويل العملات في القيود بناءً على سعر الصرف.

### 4. واجهة المستخدم (UI Design)

#### التصميم العام
- **الاتجاه**: RTL بالكامل
- **اللغة الافتراضية**: العربية
- **الثيم**: Dark/Light mode
- **Sidebar**: قائمة جانبية قابلة للطي مع أيقونات
- **التصميم**: Material Design عبر MudBlazor

#### صفحات المحاسبة

| الصفحة | المسار | الوصف |
|--------|--------|-------|
| لوحة التحكم | `/` | ملخص مالي، رسوم بيانية، آخر القيود |
| دليل الحسابات | `/accounting/accounts` | عرض شجري تفاعلي مع بحث |
| إضافة حساب | `/accounting/accounts/create` | نموذج مع اختيار الحساب الأب |
| تعديل حساب | `/accounting/accounts/edit/{id}` | نموذج تعديل |
| القيود اليومية | `/accounting/journal-entries` | جدول مع فلترة بالتاريخ والحالة |
| إضافة قيد | `/accounting/journal-entries/create` | نموذج مع جدول أسطر ديناميكي |
| عرض قيد | `/accounting/journal-entries/{id}` | عرض تفصيلي مع إمكانية الترحيل |
| ميزان المراجعة | `/accounting/trial-balance` | تقرير مع فلترة بالفترة |
| كشف حساب | `/accounting/account-statement` | حركات حساب معين مع الرصيد |

---

## قرارات التأسيس (بناءً على طلب المستخدم)

- **قاعدة البيانات**: SQL Server.
- **مكتبة UI**: MudBlazor (مكتبة مجانية ومفتوحة المصدر).
- **اللغة**: دعم اللغتين العربية والإنجليزية من البداية.
- **الترقيم**: ترقيم حر ولكن يجب أن يتبع القواعد المحاسبية.
- **العملة**: دعم عملات متعددة.
- **الهيكلية**: فصل مشروع API عن مشروع Blazor Client في نفس مجلد الحل (Solution).

---

## خطة التحقق (Verification Plan)

### اختبارات آلية
- Unit tests لقواعد العمل (توازن القيد، منع الحذف، إلخ)
- Integration tests لـ API endpoints
- `dotnet build` للتأكد من بناء جميع المشاريع
- `dotnet test` لتشغيل الاختبارات

### تحقق يدوي
- تشغيل النظام محلياً والتنقل بين الصفحات
- إنشاء حسابات وقيود تجريبية
- التحقق من ميزان المراجعة (يجب أن يتوازن)
- التحقق من عمل RTL والعربية بشكل صحيح

---

## الخطوات التنفيذية للمرحلة الأولى

```
1. إنشاء هيكل الحل (Solution Structure) مع جميع المشاريع
2. بناء طبقة Domain (الكيانات وقواعد العمل)
3. بناء طبقة Infrastructure (DbContext, Migrations, Seed Data)
4. بناء طبقة Application (Commands, Queries, DTOs)
5. بناء API (Controllers, Middleware, Authentication)
6. تصميم وبناء واجهة المستخدم (Blazor Client)
   - Layout وتصميم عام
   - دليل الحسابات (شجرة تفاعلية + CRUD)
   - القيود اليومية (قائمة + نموذج إضافة)
   - ميزان المراجعة
   - كشف حساب
   - لوحة التحكم
7. الاختبار والتحقق
```

---

## 🔍 المرحلة الثانية (الحالية): إدارة الموظفين (HR Module - Employees)

### 1. الهدف
إنشاء شاشة إدارة الموظفين وإتاحة ربط كل موظف بمستخدم (User) في النظام لتوحيد الصلاحيات والبيانات.

### 2. التغييرات المقترحة

#### [NEW] ERPSystem.Domain/HR/Entities/Employee.cs
- `Id` (int) - PK
- `EmployeeNumber` (string) - رقم الموظف (فريد)
- `FirstNameAr`, `LastNameAr` (string) - الاسم بالعربي
- `FirstNameEn`, `LastNameEn` (string?) - الاسم بالإنجليزي
- `Department` (string) - القسم
- `Position` (string) - المسمى الوظيفي
- `HireDate` (DateTime) - تاريخ التعيين
- `IsActive` (bool) - حالة الموظف
- `UserId` (int?) - FK إلى `AppUser` (ربط الموظف بمستخدم)
- يرث من `AuditableEntity` لتعقب التعديلات.

#### [MODIFY] ERPSystem.Infrastructure/Data/ERPDbContext.cs
- إضافة `DbSet<Employee> Employees`
- إعداد العلاقة One-to-One أو One-to-Many بين `Employee` و `AppUser` في `OnModelCreating`.
- إنشاء Migration جديد وتطبيقه.

#### [NEW] ERPSystem.Application/HR/Employees/
- **Commands**:
  - `CreateEmployeeCommand` (مع `UserId`)
  - `UpdateEmployeeCommand` (مع `UserId`)
  - `DeleteEmployeeCommand`
- **Queries**:
  - `GetEmployeesQuery` (يجلب الموظفين مع اسم المستخدم المرتبط)
  - `GetEmployeeByIdQuery`

#### [NEW] ERPSystem.API/Controllers/EmployeesController.cs
- واجهة الـ API للتحكم في الموظفين (CRUD).

#### [NEW] ERPSystem.Client/Pages/HR/Employees.razor
- جدول لعرض الموظفين.
- زر "إضافة موظف" ونافذة منبثقة (MudDialog).
- داخل النافذة المنبثقة: 
  - إدخال بيانات الموظف.
  - قائمة منسدلة (MudSelect) لاختيار `AppUser` المرتبط (يتم جلب قائمة المستخدمين من الـ API).

### 3. أسئلة مفتوحة
> [!IMPORTANT]
> هل ترغب في أن يقوم النظام بإنشاء "حساب مستخدم (AppUser)" بشكل تلقائي عند إضافة موظف جديد إذا تم اختيار ذلك، أم تفضل أن يكون إنشاء المستخدم خطوة منفصلة ثم يتم ربطه بالموظف من شاشة الموظفين؟

### 4. التحقق
- بناء وتشغيل النظام وتجربة ربط مستخدم موجود بموظف جديد.

---

## 🔍 المرحلة الثالثة: موديول المشتريات (Procurement Module)

### 1. الهدف
بناء دورة مشتريات كاملة تبدأ من طلب الشراء مروراً بعروض الموردين وأوامر الشراء وتنتهي بالاستلام والفحص، مع إدارة كاملة للموردين والتقارير.

### 2. الكيانات المقترحة (Domain Entities)

سيتم إنشاء مجلد جديد `ERPSystem.Domain/Procurement/Entities/`:

1. **طلب شراء (Purchase Request)**
   - `PurchaseRequest` (الرقم، التاريخ، الإدارة/القسم الطالب، تاريخ الاحتياج، الحالة: مسودة، بانتظار الموافقة، معتمد، مرفوض، مغلق)
   - `PurchaseRequestLine` (الصنف `ItemId`، الكمية، وحدة القياس، الوصف التفصيلي)

2. **عروض الموردين (Supplier Quotations)**
   - `SupplierQuotation` (رقم العرض، المورد `VendorId`، مرتبط بطلب الشراء، تاريخ الصلاحية، إجمالي العرض، الحالة: مسودة، مقدم، مقبول، مستبعد)
   - `SupplierQuotationLine` (الصنف، الكمية، السعر الإفرادي، الإجمالي)

3. **مقارنة الأسعار (Price Comparison)**
   - *ملاحظة تصميمة:* مقارنة الأسعار ستكون ميزة/خدمة (Service) في واجهة المستخدم تقوم بجلب جميع `SupplierQuotation` المرتبطة بطلب شراء معين، وتعرضها في جدول مقارنة لتسهيل اختيار العرض الأفضل وتحويله مباشرة إلى أمر شراء. يمكن حفظ النتيجة كتحديث لحالة العرض.

4. **أمر الشراء (Purchase Order)**
   - `PurchaseOrder` (رقم الأمر، التاريخ، المورد، مرتبط بطلب شراء وعرض سعر، شروط الدفع، الإجمالي، الضريبة، الصافي، تاريخ التسليم المتوقع، الحالة: مسودة، معتمد، مرسل للمورد، مستلم جزئياً، مستلم كلياً، ملغي)
   - `PurchaseOrderLine` (الصنف، الكمية، السعر، الإجمالي، الكمية المستلمة)

5. **متابعة الموردين (Supplier Follow-up)**
   - `SupplierFollowUp` (تاريخ المتابعة، المورد، مرتبط بأمر شراء، نوع التواصل: هاتف/إيميل/اجتماع، النتيجة، الملاحظات، تاريخ المتابعة القادم)

6. **محضر استلام (Goods Receipt)**
   - سيتم إنشاء كيان منفصل `GoodsReceipt` (رقم المحضر، أمر الشراء المرتبط، التاريخ، المورد، المستلم، الملاحظات) و `GoodsReceiptLine` لتوثيق استلام البضاعة كمستند مشتريات فقط. بناءً على توجيهاتك، لن يؤثر هذا مستند على المخزون حالياً، وسيتم ترحيل تأثيره على المخزون لاحقاً عند اكتمال موديول المخازن.

7. **تقرير فحص استلام (Receipt Inspection Report)**
   - `ReceiptInspection` (رقم التقرير، الفاحص، التاريخ، مرتبط بمحضر الاستلام `GoodsReceiptId` وأمر الشراء، الحالة: مقبول كلياً، مقبول جزئياً، مرفوض)
   - `ReceiptInspectionLine` (الصنف، الكمية المستلمة، الكمية المقبولة، الكمية المرفوضة، سبب الرفض)

8. **الموردين (Suppliers)**
   - سيتم الاستمرار في استخدام كيان `Vendor` الموجود مسبقاً في موديول المحاسبة `Accounting/Entities/Vendor.cs`. يمكننا إضافة تبويبة خاصة في شاشة الموردين لعرض الحركات الخاصة بالمشتريات.

9. **الإعدادات (Settings)**
   - `ProcurementSettings` تشمل:
     - إعدادات تسلسل الأرقام التلقائية لطلبات وأوامر الشراء.
     - **وقت الفحص**: خيار يحدد هل الفحص يتم "قبل" الاستلام أم "بعد" الاستلام (القيمة الافتراضية: قبل).
     - **سلاسل الموافقات**: إعداد وتلخيص دورات الموافقة (Approval Chains) على طلبات وأوامر الشراء.

### 3. تقارير المشتريات (Procurement Reports)
سيتم توفير تقارير شاملة تشمل:
- مشتريات فترة (حسب المورد أو الصنف).
- أوامر الشراء المتأخرة عن التسليم.
- تقييم الموردين (بناءً على سرعة التوصيل وجودة الفحص).
- تحليل الأسعار.

### 4. واجهة المستخدم (UI Pages)
- `/procurement/purchase-requests`: إدارة طلبات الشراء.
- `/procurement/quotations`: إدارة عروض الموردين وشاشة مقارنة الأسعار.
- `/procurement/purchase-orders`: إدارة أوامر الشراء وطباعتها.
- `/procurement/supplier-followups`: شاشة لمتابعة الموردين وتوثيق التواصل.
- `/procurement/receipts`: شاشة محضر الاستلام (تؤثر على المخزون).
- `/procurement/inspections`: شاشة تقارير الفحص.
- `/procurement/reports`: مركز تقارير المشتريات.
- `/procurement/settings`: إعدادات الموديول.

### 5. الصلاحيات (Authorization & Permissions)
تطبيق نظام صلاحيات صارم (Role-based / Claims-based) بحيث يتم تحديد من يمكنه:
- إنشاء طلبات الشراء.
- الموافقة على طلبات وأوامر الشراء (بناءً على سلاسل الموافقة).
- تسجيل محاضر الاستلام أو الفحص.
- الاطلاع على تسعيرات الموردين وعروضهم.
- تعديل إعدادات المشتريات.
لن يتمكن أي مستخدم من القيام بإجراء دون امتلاك الصلاحية (Claim) المخصصة لذلك.

### 6. دورة العمل المتفق عليها
- محضر الاستلام الحالي سيكون مستند مشتريات فقط ولا يتدخل في رصيد المخزون، حتى يتم استكمال موديول المخازن بشكل كامل لتلافي أي تعقيدات.
- النظام سيدعم تسلسل الموافقات للطلبات والأوامر ويمكن إدارته عبر شاشة الإعدادات.
- وقت الفحص يتم تحديده من الإعدادات بمرونة (قبل/بعد) مع جعل "قبل" هو الافتراضي.
- **تطبيق نظام صلاحيات كامل** على جميع وظائف وشاشات المشتريات لضمان أمن وسرية العمليات.

---

## 🔍 المرحلة الرابعة: مديول نقاط البيع (POS Module)

### ملخص المشروع
بناء مديول نقاط بيع (POS) متكامل لنظام ERP القائم على .NET 10 / Blazor WebAssembly. يدعم المديول العمل دون اتصال (Offline-First PWA)، السداد المتعدد، المرتجعات، البيع الآجل، إدارة الجلسات والخزينة، مع تكامل كامل مع مديولات المخازن والمحاسبة وإدارة العملاء.

### تحليل البنية القائمة
| العنصر | الوصع الحالي |
|--------|-------------|
| **الإطار** | .NET 10, Blazor WASM (Client), ASP.NET Core Web API |
| **المعمارية** | Clean Architecture + CQRS (MediatR) + FluentValidation + Mapster |
| **قاعدة البيانات** | SQL Server (LocalDB) + EF Core 10 |
| **المكونات الأمامية** | MudBlazor 9.4.0 (Material Design, RTL) |
| **المصادقة** | JWT Bearer مخصص + BCrypt + صلاحيات دقيقة |
| **المديولات الناضجة** | المحاسبة (22 كيان)، المخازن (13 كيان)، الموارد البشرية (14)، المشتريات (12)، الهوية (6) |
| **وحدة POS** | ❌ غير موجودة — يوجد زر "المبيعات" يشير لصفحة "قيد التطوير" |

### القرارات المعتمدة ✅
> [!NOTE]
> ### قرارات التصميم — تمت الموافقة عليها
>
> 1. ✅ **قوائم الأسعار** → في مديول المخازن لدعم مديولات مبيعات مستقبلية
> 2. ✅ **طريقة الدفع** → جدول `PaymentMethod` مستقل ومشترك (بدلاً من Enum)
> 3. ✅ **البيع الآجل** → مدعوم بدون نظام حد ائتماني (لا `CreditLimit` على العميل)
> 4. ✅ **المستودعات** → خيار قابل للضبط في الإعدادات (واحد أو متعدد)
> 5. ✅ **الضريبة** → نسبة موحدة على مستوى نقطة البيع (حالياً 0% مع دعم تغييرها مستقبلاً)
> 6. ✅ **الباركود** → ماسح USB فقط (keyboard input) — لا دعم كاميرا
> 7. ✅ **الطباعة** → دعم أنواع متعددة من الطابعات (ESC/POS حرارية 58mm/80mm + طباعة المتصفح)
> 8. ✅ **العملة** → الدينار الليبي فقط (LYD)
> 9. ✅ **الفروع** → عدة فروع مدعومة
> 10. ✅ **نقاط البيع** → 2-3 نقاط بيع مع **نقطة ماستر واحدة** دائماً
> 11. ✅ **لا تعديل على كيان Customer** — البيع الآجل يُرحّل لحساب العميل المحاسبي الموجود

> [!IMPORTANT]
> ### مفهوم نقطة البيع الماستر (Master POS)
>
> نقطة البيع الماستر تتميز بـ:
> - القدرة على إغلاق ورديات النقاط الأخرى (Hard Close)
> - عرض تقارير جميع النقاط
> - إدارة الإعدادات المركزية
> - إعطاء صلاحية `IsMaster = true` في `PosConfig`

### المراحل المقترحة
```mermaid
gantt
    title مراحل تنفيذ مديول POS
    dateFormat  YYYY-MM-DD
    axisFormat %d/%m

    section المرحلة 1
    طبقة المجال - الكيانات والعلاقات    :m1, 2026-06-06, 5d

    section المرحلة 2
    طبقة التطبيق - CQRS والمنطق         :m2, after m1, 7d

    section المرحلة 3
    طبقة API والمزامنة                   :m3, after m2, 4d

    section المرحلة 4
    البنية التحتية للعمل دون اتصال       :m4, after m2, 5d

    section المرحلة 5
    واجهات المستخدم - شاشات POS          :m5, after m3, 10d

    section المرحلة 6
    التكامل والاختبار                    :m6, after m5, 5d
```

### المرحلة 1: طبقة المجال (Domain Layer)
إنشاء جميع كيانات POS والكيانات المشتركة (قوائم الأسعار، طرق الدفع) مع العلاقات والقواعد التجارية.

#### 1.1 الكيانات المشتركة (تضاف لمديولات قائمة)

##### PriceList — يضاف في `ERPSystem.Domain/Entities/Inventory/`
```csharp
public class PriceList : AuditableEntity
{
    public string Code { get; set; }           // "RETAIL", "WHOLESALE"
    public string NameAr { get; set; }
    public string? NameEn { get; set; }
    public PriceListType Type { get; set; }    // Fixed, Dynamic
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }

    // للقوائم الديناميكية
    public decimal? MarkupPercentage { get; set; }     // هامش الربح %
    public decimal? DiscountPercentage { get; set; }    // خصم %
    public int? BasePriceListId { get; set; }           // القائمة الأساسية
    public PriceList? BasePriceList { get; set; }

    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }

    public ICollection<PriceListItem> Items { get; set; }
}
```

##### PriceListItem — يضاف في `ERPSystem.Domain/Entities/Inventory/`
```csharp
public class PriceListItem : AuditableEntity
{
    public int PriceListId { get; set; }
    public PriceList PriceList { get; set; }
    public int ItemId { get; set; }
    public Item Item { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal? MinQuantity { get; set; }   // سعر الكمية
    public decimal? MaxDiscount { get; set; }    // أقصى خصم مسموح
}
```

##### PaymentMethod — يضاف في `ERPSystem.Domain/Entities/`
```csharp
public class PaymentMethod : AuditableEntity
{
    public string Code { get; set; }            // "CASH", "VISA", "MADA"
    public string NameAr { get; set; }
    public string? NameEn { get; set; }
    public PaymentMethodType Type { get; set; } // Cash, BankCard, BankTransfer, Credit
    public bool IsActive { get; set; } = true;

    // ربط محاسبي
    public int? AccountId { get; set; }         // الحساب المحاسبي المرتبط
    public Account? Account { get; set; }
    public int? BankId { get; set; }            // للبطاقات البنكية
    public Bank? Bank { get; set; }
    public int? SafeId { get; set; }            // للنقدي
    public Safe? Safe { get; set; }

    public bool RequiresReference { get; set; }  // يتطلب رقم مرجعي (رقم العملية)
    public bool AllowRefund { get; set; } = true;
}
```

> [!NOTE]
> **لا تعديل على كيان `Customer`** — البيع الآجل يتم بربط الفاتورة بالعميل وترحيل المبلغ المتبقي
> لحسابه المحاسبي (`AccountId` الموجود حالياً في `Customer`). لا حاجة لحقل `CreditLimit`.

#### 1.2 كيانات POS الأساسية
جميع الكيانات التالية تُنشأ في `ERPSystem.Domain/Entities/POS/`

##### PosConfig — إعدادات نقطة البيع
```csharp
public class PosConfig : AuditableEntity
{
    public string Code { get; set; }                // "POS-001"
    public string NameAr { get; set; }
    public string? NameEn { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsMaster { get; set; }              // نقطة البيع الماستر

    // المستودع والموقع
    public int DefaultWarehouseId { get; set; }     // المستودع الافتراضي
    public Warehouse DefaultWarehouse { get; set; }
    public bool AllowMultipleWarehouses { get; set; } // السماح باختيار مستودعات أخرى

    // الإعدادات المالية
    public int DefaultPriceListId { get; set; }
    public PriceList DefaultPriceList { get; set; }
    public int CashPaymentMethodId { get; set; }       // طريقة الدفع النقدي الافتراضية
    public PaymentMethod CashPaymentMethod { get; set; }

    // الحسابات المحاسبية
    public int RevenueAccountId { get; set; }          // حساب إيرادات المبيعات
    public Account RevenueAccount { get; set; }
    public int CostOfGoodsAccountId { get; set; }      // حساب تكلفة البضاعة المباعة
    public Account CostOfGoodsAccount { get; set; }
    public int InventoryAccountId { get; set; }         // حساب المخزون
    public Account InventoryAccount { get; set; }
    public int? TaxAccountId { get; set; }              // حساب الضريبة
    public Account? TaxAccount { get; set; }
    public int? DiscountAccountId { get; set; }         // حساب الخصومات
    public Account? DiscountAccount { get; set; }
    public int? CustomerReceivableAccountId { get; set; } // حساب ذمم العملاء (للآجل)
    public Account? CustomerReceivableAccount { get; set; }

    // إعدادات التشغيل
    public decimal TaxRate { get; set; }                // نسبة الضريبة % (حالياً 0)
    public bool TaxInclusive { get; set; }              // الأسعار شاملة الضريبة
    public int RefundDaysLimit { get; set; } = 30;      // مدة صلاحية المرتجع بالأيام
    public decimal CashDropThreshold { get; set; }      // حد التنبيه لسحب النقدية
    public bool AllowNegativeInventory { get; set; }    // السماح بالمخزون السالب (للأوفلاين)
    public bool AllowCreditSale { get; set; }           // السماح بالبيع الآجل
    public bool RequireCustomerForCredit { get; set; } = true; // إلزام اختيار عميل للآجل

    // طباعة
    public string? ReceiptHeader { get; set; }          // رأس الإيصال
    public string? ReceiptFooter { get; set; }          // ذيل الإيصال
    public string? PrinterName { get; set; }            // اسم الطابعة
    public PrinterType PrinterType { get; set; }        // نوع الطابعة
    public int PrinterWidth { get; set; } = 80;         // عرض الطباعة (58mm أو 80mm)

    public ICollection<PosConfigPaymentMethod> PaymentMethods { get; set; }
    public ICollection<PosConfigWarehouse> Warehouses { get; set; }  // المستودعات المسموحة
    public ICollection<PosSession> Sessions { get; set; }
}
```

##### PosConfigWarehouse — المستودعات المسموحة لنقطة البيع
```csharp
public class PosConfigWarehouse : BaseEntity
{
    public int PosConfigId { get; set; }
    public PosConfig PosConfig { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; }
    public bool IsDefault { get; set; }
}
```

##### PosConfigPaymentMethod — طرق الدفع المعتمدة لنقطة البيع
```csharp
public class PosConfigPaymentMethod : BaseEntity
{
    public int PosConfigId { get; set; }
    public PosConfig PosConfig { get; set; }
    public int PaymentMethodId { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }
}
```

##### PosSession — الوردية / الجلسة
```csharp
public class PosSession : AuditableEntity
{
    public string SessionNumber { get; set; }           // رقم تسلسلي فريد
    public int PosConfigId { get; set; }
    public PosConfig PosConfig { get; set; }

    // معلومات الكاشير
    public int OpenedByUserId { get; set; }
    public AppUser OpenedByUser { get; set; }
    public int? ClosedByUserId { get; set; }
    public AppUser? ClosedByUser { get; set; }

    // التوقيتات
    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    // الأرصدة
    public decimal OpeningBalance { get; set; }         // العهدة الافتتاحية
    public decimal? ClosingBalance { get; set; }        // الرصيد الفعلي عند الإغلاق
    public decimal? ExpectedBalance { get; set; }       // الرصيد الدفتري المتوقع
    public decimal? Difference { get; set; }            // العجز / الزيادة
    public string? DifferenceNotes { get; set; }        // ملاحظات العجز

    // الحالة
    public PosSessionStatus Status { get; set; }        // Open, SoftClosed, HardClosed
    public bool IsSynced { get; set; }                  // هل تمت المزامنة؟
    public DateTime? SyncedAt { get; set; }

    // القيد المحاسبي المجمع
    public int? JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }

    public ICollection<PosOrder> Orders { get; set; }
    public ICollection<PosCashMovement> CashMovements { get; set; }
}
```

##### PosOrder — الفاتورة (رأس الطلب)
```csharp
public class PosOrder : AuditableEntity
{
    public string OrderNumber { get; set; }             // رقم فريد
    public int SessionId { get; set; }
    public PosSession Session { get; set; }

    // العميل (اختياري)
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    // التاريخ والوقت
    public DateTime OrderDate { get; set; }

    // المبالغ
    public decimal SubTotal { get; set; }               // الإجمالي قبل الضريبة والخصم
    public decimal DiscountAmount { get; set; }         // قيمة الخصم الإجمالي
    public decimal DiscountPercentage { get; set; }     // نسبة الخصم على الفاتورة
    public decimal TaxableAmount { get; set; }          // المبلغ الخاضع للضريبة
    public decimal TaxAmount { get; set; }              // قيمة الضريبة
    public decimal TotalAmount { get; set; }            // الإجمالي النهائي
    public decimal PaidAmount { get; set; }             // المبلغ المدفوع
    public decimal ChangeAmount { get; set; }           // الباقي (الفكة)
    public decimal RemainingAmount { get; set; }        // المبلغ المتبقي (للآجل)

    // الحالة والنوع
    public PosOrderStatus Status { get; set; }          // Draft, Completed, Refunded, PartiallyRefunded, Cancelled
    public PosOrderType Type { get; set; }              // Sale, Refund, CreditSale

    // مرجع المرتجع
    public int? OriginalOrderId { get; set; }           // الفاتورة الأصلية (في حالة المرتجع)
    public PosOrder? OriginalOrder { get; set; }

    // المزامنة
    public string? LocalId { get; set; }                // المعرف المحلي (للأوفلاين)
    public bool IsSynced { get; set; }
    public DateTime? SyncedAt { get; set; }

    // ملاحظات
    public string? Notes { get; set; }

    public ICollection<PosOrderLine> Lines { get; set; }
    public ICollection<PosPayment> Payments { get; set; }
    public ICollection<PosOrder> RefundOrders { get; set; }
}
```

##### PosOrderLine — بنود الفاتورة
```csharp
public class PosOrderLine : BaseEntity
{
    public int OrderId { get; set; }
    public PosOrder Order { get; set; }
    public int ItemId { get; set; }
    public Item Item { get; set; }

    public string ItemNameAr { get; set; }              // نسخة ثابتة من اسم المنتج
    public string? ItemBarcode { get; set; }            // الباركود المستخدم

    public decimal Quantity { get; set; }
    public int UnitOfMeasureId { get; set; }
    public UnitOfMeasure UnitOfMeasure { get; set; }
    public decimal UnitPrice { get; set; }              // سعر الوحدة
    public decimal UnitCost { get; set; }               // تكلفة الوحدة (WAC)

    public decimal DiscountPercentage { get; set; }     // نسبة الخصم على البند
    public decimal DiscountAmount { get; set; }         // قيمة الخصم
    public decimal TaxAmount { get; set; }              // الضريبة
    public decimal LineTotal { get; set; }              // الإجمالي النهائي للبند

    public int LineOrder { get; set; }                  // ترتيب البند
    public string? Notes { get; set; }

    // مرجع المرتجع
    public int? OriginalLineId { get; set; }            // البند الأصلي (في حالة المرتجع)
    public decimal? ReturnedQuantity { get; set; }      // الكمية المرتجعة من هذا البند
}
```

##### PosPayment — المدفوعات (يدعم السداد المتعدد)
```csharp
public class PosPayment : AuditableEntity
{
    public int OrderId { get; set; }
    public PosOrder Order { get; set; }
    public int PaymentMethodId { get; set; }
    public PaymentMethod PaymentMethod { get; set; }

    public decimal Amount { get; set; }                 // المبلغ المدفوع
    public DateTime PaymentDate { get; set; }
    public string? Reference { get; set; }              // رقم العملية / المرجع

    public PosPaymentType Type { get; set; }            // Payment, Refund, DebtCollection
    public string? Notes { get; set; }

    // للدفعات غير المخصصة (تحصيل ديون)
    public bool IsUnallocated { get; set; }
    public bool IsAllocated { get; set; }               // هل تم تخصيصها من المحاسب؟
}
```

##### PosCashMovement — حركات الخزينة
```csharp
public class PosCashMovement : AuditableEntity
{
    public int SessionId { get; set; }
    public PosSession Session { get; set; }

    public PosCashMovementType Type { get; set; }       // CashIn, CashOut, CashDrop, PettyCash
    public decimal Amount { get; set; }
    public string Reason { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public DateTime MovementDate { get; set; }

    // الموظف المسؤول
    public int PerformedByUserId { get; set; }
    public AppUser PerformedByUser { get; set; }
}
```

#### 1.3 التعدادات (Enums)
##### `ERPSystem.Domain/Enums/POS/`
```csharp
public enum PriceListType { Fixed, Dynamic }

public enum PaymentMethodType { Cash, BankCard, BankTransfer, Credit, Other }

public enum PosSessionStatus { Open, SoftClosed, HardClosed }

public enum PosOrderStatus { Draft, Completed, Refunded, PartiallyRefunded, Cancelled }

public enum PosOrderType { Sale, Refund, CreditSale }

public enum PosPaymentType { Payment, Refund, DebtCollection }

public enum PosCashMovementType { CashIn, CashOut, CashDrop, PettyCash }

public enum PrinterType { Browser, EscPos58mm, EscPos80mm }  // أنواع الطابعات المدعومة
```

#### 1.4 مخطط العلاقات (ERD)
```mermaid
erDiagram
    PosConfig ||--o{ PosSession : "has sessions"
    PosConfig ||--o{ PosConfigPaymentMethod : "has payment methods"
    PosConfig }o--|| Warehouse : "linked to warehouse"
    PosConfig }o--|| PriceList : "default price list"
    PosConfig }o--|| Account : "revenue account"
    PosConfig }o--|| Account : "COGS account"

    PosSession ||--o{ PosOrder : "contains orders"
    PosSession ||--o{ PosCashMovement : "cash movements"
    PosSession }o--o| JournalEntry : "closing journal entry"
    PosSession }o--|| AppUser : "opened by"

    PosOrder ||--o{ PosOrderLine : "has lines"
    PosOrder ||--o{ PosPayment : "has payments"
    PosOrder }o--o| Customer : "sold to"
    PosOrder }o--o| PosOrder : "refund of original"

    PosOrderLine }o--|| Item : "product"
    PosOrderLine }o--|| UnitOfMeasure : "unit"

    PosPayment }o--|| PaymentMethod : "paid via"

    PosConfigPaymentMethod }o--|| PaymentMethod : "method"

    PosConfig ||--o{ PosConfigWarehouse : "allowed warehouses"
    PosConfigWarehouse }o--|| Warehouse : "warehouse"

    PriceList ||--o{ PriceListItem : "has items"
    PriceListItem }o--|| Item : "for item"

    PaymentMethod }o--o| Account : "linked account"
    PaymentMethod }o--o| Bank : "linked bank"
    PaymentMethod }o--o| Safe : "linked safe"
```

#### المخرجات — ملفات المرحلة 1

##### المجال (Domain)
| الملف | الحالة | المسار |
|-------|--------|--------|
| PriceList.cs | [NEW] | `Entities/Inventory/` |
| PriceListItem.cs | [NEW] | `Entities/Inventory/` |
| PaymentMethod.cs | [NEW] | `Entities/` |
| PosConfig.cs | [NEW] | `Entities/POS/` |
| PosConfigPaymentMethod.cs | [NEW] | `Entities/POS/` |
| PosSession.cs | [NEW] | `Entities/POS/` |
| PosOrder.cs | [NEW] | `Entities/POS/` |
| PosOrderLine.cs | [NEW] | `Entities/POS/` |
| PosPayment.cs | [NEW] | `Entities/POS/` |
| PosCashMovement.cs | [NEW] | `Entities/POS/` |
| PosConfigWarehouse.cs | [NEW] | `Entities/POS/` |

##### التعدادات (Enums)
| الملف | الحالة | المسار |
|-------|--------|--------|
| PriceListType.cs | [NEW] | `Enums/` |
| PaymentMethodType.cs | [NEW] | `Enums/` |
| PosSessionStatus.cs | [NEW] | `Enums/POS/` |
| PosOrderStatus.cs | [NEW] | `Enums/POS/` |
| PosOrderType.cs | [NEW] | `Enums/POS/` |
| PosPaymentType.cs | [NEW] | `Enums/POS/` |
| PosCashMovementType.cs | [NEW] | `Enums/POS/` |
| PrinterType.cs | [NEW] | `Enums/POS/` |

##### البنية التحتية (Infrastructure) — تكوينات EF Core
| الملف | الحالة | المسار |
|-------|--------|--------|
| PriceListConfiguration.cs | [NEW] | `Data/Configurations/Inventory/` |
| PriceListItemConfiguration.cs | [NEW] | `Data/Configurations/Inventory/` |
| PaymentMethodConfiguration.cs | [NEW] | `Data/Configurations/` |
| PosConfigConfiguration.cs | [NEW] | `Data/Configurations/POS/` |
| PosSessionConfiguration.cs | [NEW] | `Data/Configurations/POS/` |
| PosOrderConfiguration.cs | [NEW] | `Data/Configurations/POS/` |
| PosPaymentConfiguration.cs | [NEW] | `Data/Configurations/POS/` |
| PosCashMovementConfiguration.cs | [NEW] | `Data/Configurations/POS/` |
| ERPDbContext.cs | [MODIFY] | إضافة DbSets الجديدة |
| IERPDbContext.cs | [MODIFY] | إضافة DbSets الجديدة |
| DbInitializer.cs | [MODIFY] | بيانات أولية لطرق الدفع والأذونات |

### المرحلة 2: طبقة التطبيق (Application Layer — CQRS)
بناء أوامر واستعلامات MediatR لجميع عمليات POS مع التحقق من الصحة والتحويل.

#### 2.1 هيكل المجلدات
```
ERPSystem.Application/
├── POS/
│   ├── DTOs/
│   │   ├── PosConfigDto.cs
│   │   ├── PosSessionDto.cs
│   │   ├── PosOrderDto.cs
│   │   ├── PosOrderLineDto.cs
│   │   ├── PosPaymentDto.cs
│   │   ├── PosCashMovementDto.cs
│   │   ├── PosSessionSummaryDto.cs        # Z-Report
│   │   ├── PosDashboardDto.cs             # لوحة بيانات POS
│   │   └── CreatePosOrderRequest.cs       # طلب إنشاء فاتورة
│   │
│   ├── Commands/
│   │   ├── Config/
│   │   │   ├── CreatePosConfig.cs
│   │   │   └── UpdatePosConfig.cs
│   │   ├── Sessions/
│   │   │   ├── OpenSession.cs
│   │   │   ├── SoftCloseSession.cs        # إغلاق محلي
│   │   │   └── HardCloseSession.cs        # إغلاق مركزي + قيد محاسبي
│   │   ├── Orders/
│   │   │   ├── CreateOrder.cs             # إنشاء فاتورة بيع
│   │   │   ├── CreateRefundOrder.cs       # فاتورة مرتجع
│   │   │   ├── CancelOrder.cs
│   │   │   └── SyncOfflineOrders.cs       # مزامنة الفواتير المعلقة
│   │   ├── Payments/
│   │   │   ├── ProcessPayment.cs          # معالجة الدفع المتعدد
│   │   │   └── CollectDebt.cs             # تحصيل دين (دفعة غير مخصصة)
│   │   └── Cash/
│   │       ├── RecordCashMovement.cs      # إضافة/سحب نقدي
│   │       └── RecordCashDrop.cs          # توريد نقدية
│   │
│   ├── Queries/
│   │   ├── GetPosConfig.cs
│   │   ├── GetAllPosConfigs.cs
│   │   ├── GetActiveSession.cs
│   │   ├── GetSessionSummary.cs           # Z-Report
│   │   ├── GetSessionOrders.cs
│   │   ├── GetOrderDetails.cs
│   │   ├── SearchOrders.cs                # بحث بالرقم/العميل/التاريخ
│   │   ├── GetPosProducts.cs              # منتجات للشاشة (مع أسعار وأرصدة)
│   │   └── GetPosDashboard.cs            # إحصائيات
│   │
│   └── Validators/
│       ├── CreateOrderValidator.cs
│       ├── ProcessPaymentValidator.cs
│       ├── OpenSessionValidator.cs
│       └── SoftCloseSessionValidator.cs
│
├── PriceLists/
│   ├── DTOs/
│   │   ├── PriceListDto.cs
│   │   └── PriceListItemDto.cs
│   ├── Commands/
│   │   ├── CreatePriceList.cs
│   │   ├── UpdatePriceList.cs
│   │   ├── SetPriceListItems.cs
│   │   └── DeletePriceList.cs
│   └── Queries/
│       ├── GetAllPriceLists.cs
│       ├── GetPriceList.cs
│       └── GetItemPrice.cs               # حساب السعر حسب القائمة
│
└── PaymentMethods/
    ├── DTOs/
    │   └── PaymentMethodDto.cs
    ├── Commands/
    │   ├── CreatePaymentMethod.cs
    │   └── UpdatePaymentMethod.cs
    └── Queries/
        └── GetAllPaymentMethods.cs
```

#### 2.2 المنطق التجاري الحرج (Core Business Logic)

##### إنشاء الفاتورة (`CreateOrder`)
```
1. التحقق من وجود جلسة مفتوحة
2. التحقق من أرصدة المنتجات (أو تجاوزها إذا AllowNegativeInventory)
3. حساب الأسعار من قائمة الأسعار (العميل أولاً → الافتراضية)
4. حجز مؤقت للمخزون (Reservation) → تحديث ReservedQuantity في ItemWarehouseBalance
5. حساب الضريبة والخصومات
6. إنشاء PosOrder + PosOrderLines
```

##### معالجة الدفع (`ProcessPayment`)
```
1. التحقق من أن المبلغ المدفوع ≥ الإجمالي (أو السماح بالآجل إذا مفعّل + عميل محدد)
2. إنشاء سجلات PosPayment (واحد أو أكثر = سداد متعدد)
3. في حالة البيع الآجل: لا تحقق من حد ائتماني — فقط التأكد من اختيار عميل
4. تحويل الحجز المؤقت إلى خصم نهائي → تحديث Quantity في ItemWarehouseBalance
5. تحديث حالة الفاتورة إلى Completed
6. إنشاء InventoryMovement من نوع GoodsIssue (مبيعات)
```

##### الإغلاق المركزي (`HardCloseSession`)
```
1. حساب ملخص الوردية:
   - إجمالي المبيعات النقدية
   - إجمالي مبيعات البطاقات (مفصلة بالبنك)
   - إجمالي البيع الآجل
   - إجمالي المرتجعات
   - إجمالي المصروفات النثرية
   - إجمالي تحصيل الديون
   - التوريدات النقدية
2. إنشاء القيد المحاسبي المجمع (Compound Journal Entry):
   مدين:
     - حساب الصندوق (النقدي الصافي)
     - حسابات البنوك المعلقة (البطاقات)
     - ذمم العملاء (الآجل)
   دائن:
     - إيرادات المبيعات
     - حساب الضريبة
3. قيد التكلفة:
   مدين: تكلفة البضاعة المباعة (COGS)
   دائن: المخزون
4. تحديث حالة الجلسة إلى HardClosed
```

### المرحلة 3: طبقة API
إنشاء نقاط نهاية RESTful API ونقاط مزامنة خاصة بالـ Offline.

#### 3.1 المتحكمات (Controllers)
##### `ERPSystem.API/Controllers/POS/`

| المتحكم | نقاط النهاية الرئيسية |
|---------|---------------------|
| **PosConfigsController** | `GET /api/pos/configs` · `GET /api/pos/configs/{id}` · `POST /api/pos/configs` · `PUT /api/pos/configs/{id}` |
| **PosSessionsController** | `POST /api/pos/sessions/open` · `POST /api/pos/sessions/{id}/soft-close` · `POST /api/pos/sessions/{id}/hard-close` · `GET /api/pos/sessions/{id}/summary` |
| **PosOrdersController** | `POST /api/pos/orders` · `POST /api/pos/orders/{id}/refund` · `POST /api/pos/orders/{id}/cancel` · `GET /api/pos/orders/{id}` · `GET /api/pos/orders/search` |
| **PosPaymentsController** | `POST /api/pos/orders/{orderId}/payments` · `POST /api/pos/payments/collect-debt` |
| **PosCashController** | `POST /api/pos/sessions/{id}/cash-movements` · `POST /api/pos/sessions/{id}/cash-drop` |
| **PosSyncController** | `POST /api/pos/sync/orders` (مزامنة مجمعة) · `GET /api/pos/sync/products` (لقطة المنتجات) · `GET /api/pos/sync/customers` (لقطة العملاء) |
| **PosDashboardController** | `GET /api/pos/dashboard` · `GET /api/pos/reports/z-report/{sessionId}` |

##### `ERPSystem.API/Controllers/PriceListsController.cs`
| نقطة النهاية | الوصف |
|-------------|-------|
| `GET /api/price-lists` | جميع قوائم الأسعار |
| `GET /api/price-lists/{id}` | قائمة بالتفاصيل والأصناف |
| `POST /api/price-lists` | إنشاء قائمة جديدة |
| `PUT /api/price-lists/{id}` | تعديل قائمة |
| `PUT /api/price-lists/{id}/items` | تحديث أصناف القائمة |

##### `ERPSystem.API/Controllers/PaymentMethodsController.cs`
| نقطة النهاية | الوصف |
|-------------|-------|
| `GET /api/payment-methods` | جميع طرق الدفع |
| `POST /api/payment-methods` | إنشاء طريقة دفع |
| `PUT /api/payment-methods/{id}` | تعديل طريقة دفع |

#### 3.2 الصلاحيات (Permissions)
```csharp
// أذونات POS الجديدة
"POS.View"                  // عرض إعدادات POS
"POS.Manage"                // إدارة إعدادات POS
"POS.Session.Open"          // فتح وردية
"POS.Session.Close"         // إغلاق وردية
"POS.Order.Create"          // إنشاء فاتورة بيع
"POS.Order.Refund"          // إنشاء مرتجع
"POS.Order.Cancel"          // إلغاء فاتورة
"POS.Order.Discount"        // منح خصومات
"POS.Cash.Movement"         // حركات نقدية
"POS.Cash.Drop"             // توريد نقدية
"POS.Report.View"           // عرض التقارير
"POS.Debt.Collect"          // تحصيل ديون
"POS.CreditSale"            // بيع آجل

// أذونات قوائم الأسعار
"PriceLists.View"
"PriceLists.Manage"

// أذونات طرق الدفع
"PaymentMethods.View"
"PaymentMethods.Manage"
```

### المرحلة 4: البنية التحتية للعمل دون اتصال (Offline Infrastructure)
تمكين POS من العمل بدون اتصال بالإنترنت مع مزامنة تلقائية عند عودة الاتصال.

#### 4.1 خدمات JavaScript Interop

##### `wwwroot/js/pos-indexeddb.js` — تخزين محلي
```
المسؤوليات:
- إنشاء قاعدة بيانات IndexedDB محلية (POS_LocalDB)
- تخزين لقطة المنتجات (الأسعار، الأرصدة، الباركودات)
- تخزين لقطة العملاء (الاسم، الهاتف، الحساب)
- تخزين الفواتير المعلقة (Pending Orders)
- تخزين حركات الخزينة المعلقة
- قراءة/كتابة/حذف البيانات المحلية

Object Stores:
  - products: { id, itemCode, nameAr, barcode, price, stock, categoryId, uomId }
  - customers: { id, code, nameAr, phone, accountId }
  - pendingOrders: { localId, orderData, createdAt, syncStatus }
  - pendingCashMovements: { localId, movementData, createdAt }
  - sessionState: { configId, sessionId, openingBalance, cashBalance }
  - syncMeta: { lastSyncTime, productsVersion, customersVersion }
```

##### `wwwroot/js/pos-sync.js` — المزامنة
```
المسؤوليات:
- فحص حالة الاتصال (navigator.onLine)
- مزامنة فورية في الخلفية (Background Sync API)
- مزامنة مجمعة يدوية (Batch Upload)
- تحديث اللقطة المحلية عند الاتصال
- معالجة التعارضات (Conflict Resolution)
- تسجيل Service Worker للعمل الخلفي
```

##### `wwwroot/js/pos-hardware.js` — الأجهزة
```
المسؤوليات:
- طباعة الإيصال — دعم أنواع متعددة:
  * طباعة المتصفح (window.print) — للطابعات العادية
  * Raw ESC/POS عبر WebUSB — للطابعات الحرارية 58mm و 80mm
  * طباعة عبر خادم طباعة محلي (Print Server) كخيار متقدم
- فتح درج النقدية (ESC/POS command)
- صوت التنبيه (Beep on scan)
- اكتشاف الطابعات المتصلة تلقائياً
```

##### `wwwroot/js/pos-backup.js` — النسخ الاحتياطي
```
المسؤوليات:
- تصدير JSON مشفر تلقائياً عند الإغلاق بدون اتصال
- Persistent Storage API لمنع حذف البيانات
- استعادة البيانات من ملف احتياطي
```

#### 4.2 خدمات Blazor (C# Interop Wrappers)
| الملف | المسؤولية |
|-------|-----------|
| `Services/POS/PosLocalStorageService.cs` | غلاف C# لـ IndexedDB JS interop |
| `Services/POS/PosSyncService.cs` | إدارة المزامنة والحالة |
| `Services/POS/PosHardwareService.cs` | التحكم بالطابعة والدرج |
| `Services/POS/PosApiService.cs` | استدعاءات API (HTTP client) |
| `Services/POS/PosOfflineService.cs` | المنطق التجاري للعمل دون اتصال |

### المرحلة 5: واجهات المستخدم (Blazor UI)
بناء شاشات POS سريعة وعملية مع دعم اللمس والعمل دون اتصال.

#### 5.1 شاشة البيع الرئيسية
##### `Pages/POS/PosTerminal.razor` — الشاشة الرئيسية
```
التخطيط (Layout):
┌────────────────────────────────────────────────────┐
│  شريط علوي: [اسم الكاشير] [الوردية] [حالة الاتصال]│
├──────────────────────┬─────────────────────────────┤
│                      │                             │
│   شبكة المنتجات     │      السلة (Cart)           │
│   (Product Grid)     │                             │
│                      │  ┌─────────────────────┐    │
│  ┌───┐ ┌───┐ ┌───┐  │  │ منتج 1   3×10 = 30 │    │
│  │   │ │   │ │   │  │  │ منتج 2   1×25 = 25 │    │
│  └───┘ └───┘ └───┘  │  │ منتج 3   2×15 = 30 │    │
│                      │  └─────────────────────┘    │
│  ┌───┐ ┌───┐ ┌───┐  │                             │
│  │   │ │   │ │   │  │  المجموع:          85.00    │
│  └───┘ └───┘ └───┘  │  الخصم:           -5.00    │
│                      │  الضريبة:          0.00    │
│  [بحث / باركود]     │  ─────────────────────     │
│  [التصنيفات]        │  الإجمالي:         80.00    │
│                      │                             │
│                      │  [اختيار عميل]    [خصم]    │
│                      │  [الدفع]  [تعليق] [إلغاء]  │
└──────────────────────┴─────────────────────────────┘
```
**الميزات:**
- بحث بالباركود (مسح أو إدخال يدوي)
- بحث بالاسم أو الكود
- شبكة منتجات مع صور مصغرة
- فلترة بالتصنيف
- تعديل الكمية والسعر والخصم مباشرة
- اختيار عميل سريع
- أزرار اختصار للعمليات الشائعة

#### 5.2 نافذة الدفع
##### `Pages/POS/Dialogs/PaymentDialog.razor`
```
┌─────────────────────────────────────┐
│         شاشة الدفع                 │
│                                     │
│  الإجمالي المطلوب:     80.00 د.ل   │
│  ─────────────────────────────      │
│                                     │
│  ┌────────┐ ┌────────┐ ┌────────┐  │
│  │  نقدي  │ │  فيزا  │ │  آجل   │  │
│  └────────┘ └────────┘ └────────┘  │
│                                     │
│  ┌──────────────────────────────┐   │
│  │ المبلغ: [        80.00    ] │   │
│  │ المرجع: [                 ] │   │
│  └──────────────────────────────┘   │
│                                     │
│  المدفوعات:                         │
│  ├─ نقدي:    50.00                  │
│  ├─ فيزا:    30.00  (ref: 1234)     │
│  │                                  │
│  المتبقي:     0.00                  │
│  الباقي:      0.00                  │
│                                     │
│      [إتمام الدفع]   [إلغاء]       │
└─────────────────────────────────────┘
```
**الميزات:**
- سداد متعدد (Split Payment)
- لوحة أرقام للإدخال السريع
- حساب الباقي تلقائياً
- البيع الآجل بدون حد ائتماني (يتطلب اختيار عميل فقط)
- طباعة الإيصال تلقائياً بعد الدفع (حسب نوع الطابعة المضبوط)

#### 5.3 شاشات إدارية أخرى

| الشاشة | المسار | الوصف |
|--------|--------|-------|
| PosTerminal.razor | `/pos` | شاشة البيع الرئيسية |
| PosSessionOpen.razor | `/pos/open-session` | فتح وردية جديدة |
| PosSessionClose.razor | `/pos/close-session` | إغلاق الوردية (جرد الدرج) |
| PosOrders.razor | `/pos/orders` | سجل الفواتير |
| PosRefund.razor | `/pos/refund` | شاشة المرتجعات |
| PosConfigs.razor | `/pos/admin/configs` | إدارة نقاط البيع |
| PosConfigForm.razor | `/pos/admin/configs/{id}` | نموذج إعدادات نقطة البيع |
| PosSessions.razor | `/pos/admin/sessions` | سجل الورديات |
| PosZReport.razor | `/pos/reports/z-report/{id}` | تقرير Z (ملخص الوردية) |
| PriceListsPage.razor | `/inventory/price-lists` | إدارة قوائم الأسعار |
| PriceListForm.razor | `/inventory/price-lists/{id}` | نموذج قائمة الأسعار |
| PaymentMethodsPage.razor | `/settings/payment-methods` | إدارة طرق الدفع |

#### 5.4 المكونات المشتركة (Dialogs & Components)

| المكون | الوصف |
|--------|-------|
| Dialogs/QuickCustomerDialog.razor | إضافة عميل سريعة (هاتف + اسم فقط) |
| Dialogs/PaymentDialog.razor | نافذة الدفع المتعدد |
| Dialogs/RefundDialog.razor | نافذة اختيار بنود المرتجع |
| Dialogs/CashMovementDialog.razor | نافذة حركة نقدية |
| Dialogs/CashDropDialog.razor | نافذة توريد نقدية |
| Dialogs/DebtCollectionDialog.razor | نافذة تحصيل ديون |
| Dialogs/DiscountDialog.razor | نافذة الخصم (بند أو فاتورة) |
| Components/ProductGrid.razor | شبكة المنتجات (بحث + فلترة) |
| Components/CartPanel.razor | لوحة السلة |
| Components/CartItem.razor | بند السلة |
| Components/NumPad.razor | لوحة أرقام للشاشات اللمسية |
| Components/ConnectionStatus.razor | مؤشر حالة الاتصال |
| Components/PosTopBar.razor | الشريط العلوي لـ POS |

#### 5.5 تخطيط POS مخصص
##### `Layout/PosLayout.razor`
تخطيط منفصل عن `MainLayout` بدون الشريط الجانبي — شاشة كاملة مُحسنة للبيع:
- لا يوجد sidebar أو navigation
- شريط علوي مصغر مع معلومات الوردية
- تحسين للشاشات اللمسية (touch-friendly)
- ألوان ومقاسات خطوط أكبر

### المرحلة 6: التكامل والتوجيه المحاسبي

#### 6.1 التكامل مع المخازن
```
عند إتمام فاتورة بيع:
1. إنشاء InventoryMovement (نوع: GoodsIssue, سبب: مبيعات POS)
2. خصم الكمية من ItemWarehouseBalance.Quantity
3. تحديث ItemWarehouseBalance.AverageCost و TotalValue
4. في حالة الأوفلاين: تأجيل حركة المخزون حتى المزامنة

عند مرتجع:
1. إنشاء InventoryMovement (نوع: SalesReturn)
2. إضافة الكمية إلى ItemWarehouseBalance
```

#### 6.2 التكامل مع المحاسبة
```
عند HardCloseSession:
═══════════════════════════════════════════════════
القيد المجمع - وردية POS #{SessionNumber}
═══════════════════════════════════════════════════

مدين:
  ├─ حساب الصندوق (Safe)           xxx  (صافي النقدي)
  ├─ حساب بنك فيزا المعلق          xxx  (مبيعات البطاقات)
  ├─ حساب بنك مدى المعلق           xxx
  └─ ذمم مدينة - عملاء              xxx  (البيع الآجل)

دائن:
  ├─ إيرادات المبيعات               xxx
  └─ ضريبة القيمة المضافة           xxx  (إن وجدت)

─────────────────────────────────────────────────
قيد التكلفة (منفصل):
─────────────────────────────────────────────────

مدين:
  └─ تكلفة البضاعة المباعة (COGS)   xxx

دائن:
  └─ المخزون                        xxx
═══════════════════════════════════════════════════
```

#### 6.3 التكامل مع CRM (العملاء)
```
- اختيار العميل → تطبيق قائمة أسعار POS الافتراضية
- البيع الآجل → يتطلب اختيار عميل فقط (لا حد ائتماني)
- المبلغ المتبقي يُرحّل لحساب العميل المحاسبي (Customer.AccountId)
- إضافة عميل سريعة → إنشاء Customer مبسط (هاتف + اسم) → مزامنة لاحقة
- تحصيل ديون → PosPayment(IsUnallocated=true) → ترحيل لحساب العميل
```

---

### خطة التحقق (Verification Plan)

#### اختبارات آلية
```bash
# بناء المشروع بنجاح
dotnet build ERPSystem.API/ERPSystem.API.csproj

# تطبيق Migration جديد
dotnet ef migrations add AddPosModule --project ERPSystem.Infrastructure --startup-project ERPSystem.API

# تحديث قاعدة البيانات
dotnet ef database update --project ERPSystem.Infrastructure --startup-project ERPSystem.API

# تشغيل الخادم والعميل
dotnet run --project ERPSystem.API
```

#### تحقق يدوي
1. **دورة حياة كاملة**: فتح وردية → بيع → مرتجع → إغلاق → التحقق من القيد المحاسبي
2. **سداد متعدد**: فاتورة بدفع نقدي + بطاقة
3. **بيع آجل**: اختيار عميل → بيع آجل بدون حد ائتماني → التحقق من ترحيل الرصيد لحساب العميل
4. **العمل بدون اتصال**: قطع الإنترنت → إنشاء فواتير → إعادة الاتصال → مزامنة
5. **Z-Report**: مطابقة الأرقام في تقرير الوردية مع الحركات الفعلية
6. **الأداء**: تحميل 1000+ منتج في الشاشة بسرعة

---

### ملخص الحجم التقديري

| العنصر | العدد |
|--------|-------|
| كيانات جديدة (Domain) | 11 (+ PosConfigWarehouse) |
| تعدادات جديدة (Enums) | 8 (+ PrinterType) |
| تعديلات على كيانات قائمة | 2 (ERPDbContext, IERPDbContext) |
| تكوينات EF Core | 8 |
| أوامر CQRS (Commands) | ~14 |
| استعلامات CQRS (Queries) | ~10 |
| متحكمات API | 7 |
| صفحات Blazor | 12 |
| مكونات/حوارات | 13 |
| ملفات JavaScript | 4 |
| خدمات Blazor | 5 |
| أذونات جديدة | 16 |
| **الإجمالي التقريبي** | **~109 ملف** |
