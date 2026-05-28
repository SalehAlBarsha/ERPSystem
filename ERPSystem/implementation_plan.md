# خطة تطوير نظام ERP - Blazor WebAssembly

## الوضع الحالي

المشروع حالياً عبارة عن قالب Blazor WebAssembly افتراضي على **.NET 10** مع الصفحات التجريبية (Counter, Weather). سنقوم بتحويله إلى نظام ERP متكامل.

---

## 🎯 رؤية المشروع وأهدافه

### الرؤية
بناء نظام ERP عربي متكامل يعمل بالكامل في المتصفح (Blazor WebAssembly) مع واجهة API خلفية آمنة، مصمم خصيصاً للشركات الصغيرة والمتوسطة.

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

## 🏗️ الهيكلية المعمارية (Clean Architecture + Modular Monolith)

### هيكل الحل (Solution Structure)

```
ERPSystem/
├── ERPSystem.slnx
│
├── src/
│   ├── ERPSystem.Domain/              # الطبقة الأساسية - الكيانات وقواعد العمل
│   │   ├── Common/                    # Base entities, Value Objects
│   │   ├── Accounting/                # كيانات المحاسبة
│   │   ├── Sales/                     # كيانات المبيعات
│   │   ├── Purchasing/                # كيانات المشتريات
│   │   ├── Inventory/                 # كيانات المخزون
│   │   └── HR/                        # كيانات الموارد البشرية
│   │
│   ├── ERPSystem.Application/         # طبقة التطبيق - Use Cases, DTOs, Interfaces
│   │   ├── Common/                    # CQRS base, Behaviors, Mappings
│   │   ├── Accounting/                # أوامر واستعلامات المحاسبة
│   │   ├── Sales/
│   │   ├── Purchasing/
│   │   ├── Inventory/
│   │   └── HR/
│   │
│   ├── ERPSystem.Infrastructure/      # طبقة البنية التحتية - EF Core, External Services
│   │   ├── Data/                      # DbContext, Migrations, Configurations
│   │   ├── Repositories/             # تنفيذ الـ Repositories
│   │   └── Services/                 # خدمات خارجية (Email, PDF, etc.)
│   │
│   ├── ERPSystem.API/                 # الخادم - ASP.NET Core Web API
│   │   ├── Controllers/
│   │   ├── Middleware/
│   │   └── Program.cs
│   │
│   └── ERPSystem.Client/              # العميل - Blazor WebAssembly (المشروع الحالي)
│       ├── Layout/
│       ├── Pages/
│       ├── Components/
│       ├── Services/                  # HTTP clients للتواصل مع API
│       └── wwwroot/
│
└── tests/
    ├── ERPSystem.Domain.Tests/
    ├── ERPSystem.Application.Tests/
    └── ERPSystem.API.Tests/
```

### مخطط الطبقات

```mermaid
graph TB
    subgraph Client["🖥️ Blazor WebAssembly Client"]
        UI[Razor Components]
        CS[Client Services]
    end
    
    subgraph API["⚡ ASP.NET Core API"]
        Controllers[Controllers]
        Middleware[Auth Middleware]
    end
    
    subgraph Application["📋 Application Layer"]
        Commands[Commands / Handlers]
        Queries[Queries / Handlers]
        DTOs[DTOs & Mappings]
    end
    
    subgraph Domain["🧱 Domain Layer"]
        Entities[Entities]
        ValueObjects[Value Objects]
        Rules[Business Rules]
    end
    
    subgraph Infrastructure["🔧 Infrastructure"]
        EF[EF Core / DbContext]
        Repos[Repositories]
        ExtServices[External Services]
    end
    
    UI --> CS
    CS -->|HTTP/JSON| Controllers
    Controllers --> Commands
    Controllers --> Queries
    Commands --> Entities
    Queries --> DTOs
    Commands --> Repos
    Queries --> Repos
    Repos --> EF
```

---

## 📦 تقسيم الموديولات (Modules)

| # | الموديول | الوصف | الأولوية | المرحلة |
|---|---------|-------|---------|---------|
| 1 | **المحاسبة (Accounting)** | دليل الحسابات، القيود، دفتر الأستاذ، ميزان المراجعة | 🔴 عالية | المرحلة 1 |
| 2 | **العملاء والموردين (Contacts)** | إدارة بيانات العملاء والموردين | 🔴 عالية | المرحلة 2 |
| 3 | **المبيعات (Sales)** | عروض الأسعار، الفواتير، المرتجعات | 🟡 متوسطة | المرحلة 3 |
| 4 | **المشتريات (Purchasing)** | أوامر الشراء، فواتير الموردين | 🟡 متوسطة | المرحلة 3 |
| 5 | **المخزون (Inventory)** | المنتجات، المستودعات، الحركات | 🟡 متوسطة | المرحلة 4 |
| 6 | **الموارد البشرية (HR)** | الموظفين، الرواتب، الإجازات | 🟢 منخفضة | المرحلة 5 |
| 7 | **التقارير (Reports)** | القوائم المالية، تقارير تحليلية | 🟡 متوسطة | مستمر |
| 8 | **الإعدادات (Settings)** | المستخدمين، الصلاحيات، إعدادات النظام | 🔴 عالية | المرحلة 1 |

---

## ⚙️ التقنيات والحزم المقترحة

| التقنية | الغرض |
|---------|-------|
| **.NET 10** | الإطار الأساسي |
| **Blazor WebAssembly** | واجهة المستخدم |
| **ASP.NET Core Web API** | الخادم الخلفي |
| **Entity Framework Core 10** | الوصول لقاعدة البيانات |
| **SQL Server / SQLite** | قاعدة البيانات |
| **MediatR** | نمط CQRS (Commands/Queries) |
| **FluentValidation** | التحقق من المدخلات |
| **Mapster** | تحويل الكيانات إلى DTOs |
| **MudBlazor** | مكتبة UI جاهزة (Material Design) |
| **ASP.NET Core Identity** | المصادقة والتفويض |

---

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
- CORS configuration للـ Blazor Client

#### [MODIFY] ERPSystem.Client (Blazor WebAssembly - المشروع الحالي)
- إزالة الصفحات التجريبية (Counter, Weather)
- تصميم Layout جديد احترافي مع sidebar
- إضافة MudBlazor
- صفحات المحاسبة:
  - `ChartOfAccounts.razor` - شجرة دليل الحسابات (عرض شجري تفاعلي)
  - `AccountForm.razor` - نموذج إضافة/تعديل حساب
  - `JournalEntries.razor` - قائمة القيود مع فلترة وبحث
  - `JournalEntryForm.razor` - نموذج إضافة قيد (جدول مدين/دائن)
  - `TrialBalance.razor` - ميزان المراجعة
  - `AccountStatement.razor` - كشف حساب
  - `Dashboard.razor` - لوحة تحكم رئيسية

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
   - سيتم إنشاء كيان منفصل `GoodsReceipt` (رقم المحضر، أمر الشراء المرتبط، التاريخ، المورد، المستلم، الملاحظات) و `GoodsReceiptLine` لتوثيق استلام البضاعة كمستند مشتريات فقط. بناءً على توجيهاتك، لن يؤثر هذا المستند على المخزون حالياً، وسيتم ترحيل تأثيره على المخزون لاحقاً عند اكتمال موديول المخازن.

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
