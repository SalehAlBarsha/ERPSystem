# مراجعة نظام الصلاحيات — تقرير موجز

التاريخ: الآن
المشروع: ERPSystem (Blazor WebAssembly + API)

## الملخّص
هذا الملف يلخّص نتائج مراجعة نظام الصلاحيات (Authorization) في المشروع، يشير إلى المشكلات الأمنية والوظيفية، ويقترح إصلاحات عملية مرتَّبة حسب الأولوية.

## الاكتشافات الرئيسية
- CORS مُرَحِّب جدًّا: سياسة "AllowBlazorClient" في `ERPSystem.API/Program.cs` تستخدم `AllowAnyOrigin()` مما يشكّل خطرًا أمنياً.
- صيغ دور المستخدم (Role) غير موحدة: يتم حاليًا إضافة claim واحد من نوع `ClaimTypes.Role` بقيمة مفصولة بفواصل في `LoginCommand.cs` (ERPSystem.Application). هذا يسبب تناقضاً مع معالجة دورات المستخدم في العميل.
- صلاحيات (Permissions) تُضاف إلى JWT كـ claims منفصلة باسم `Permission` — هذا متوافق عمومًا، لكن يُنصح بتوحيد اسم النوع ومراعاة الحالة (case-insensitive) عند المطابقة.
- بعض نقاط النهاية على الخادم محمية بـ `[Authorize]` فقط (مثل `RolesController`) بينما الواجهة تتوقّع سياسات محددة مثل `Settings.Roles`.
- للمستخدم الأدمن تُدرج جميع الصلاحيات في التوكن، مما قد يؤدي إلى زيادة حجم التوكن ومشاكل عند تعديل الصلاحيات قبل انتهاء صلاحية التوكن.

## توصيات سريعة ومرتبطة بالملفات
1) أولوية عالية — تقييد CORS
   - ملف: `ERPSystem.API/Program.cs`
   - تغيير `AllowAnyOrigin()` إلى `WithOrigins("https://localhost:5001")` أو العنوان الحقيقي للعميل.

2) أولوية متوسطة — إصلاح إضافة دورية الدور في التوكن
   - ملف: `ERPSystem.Application/Identity/Auth/Commands/LoginCommand.cs`
   - استبدال إضافة دور واحد مفصول بفواصل بجملة من الclaims لكل دور:

```csharp
foreach (var role in user.Roles)
{
	tokenDescriptor.Subject.AddClaim(new Claim(ClaimTypes.Role, role.NameEn ?? role.NameAr));
}
```

3) أولوية متوسطة — تحسين فحص صلاحيات في Handler
   - ملفان: `ERPSystem.API/Security/PermissionPolicyProvider.cs` و `ERPSystem/Security/PermissionPolicyProvider.cs`
   - استخدم مقارنة غير حساسة لحالة الأحرف وHashSet للبحث:

```csharp
var permissionClaims = context.User.Claims
	.Where(c => string.Equals(c.Type, "Permission", StringComparison.OrdinalIgnoreCase))
	.Select(c => c.Value)
	.ToHashSet(StringComparer.OrdinalIgnoreCase);
if (permissionClaims.Contains(requirement.Permission)) context.Succeed(requirement);
```

4) أولوية متوسطة — حماية Endpoints بمطابقة السياسات
   - مثال: `RolesController` قد يحتاج `[Authorize(Policy = "Settings.Roles")]` أو تحقق أدق على الإجراءات.

5) اعتبار هندسي — إعادة التفكير بإدراج كل الصلاحيات في JWT
   - خيارات: تقليل مدة صلاحية التوكن، اعتماد refresh tokens، أو إرسال فقط أدوار/علامة isAdmin وطلب صلاحيات مفصّلة من الخادم عند الحاجة.

## خطوات يدوية للاختبار بعد التعديلات
1. بناء المشروع (Visual Studio أو `dotnet build`).
2. تسجيل دخول كمستخدم عادي -> التأكد من عدم ظهور عناصر واجهة غير مصرح بها وعودة 403 عند استدعاء API المحمي دون صلاحية.
3. تسجيل دخول كمشرف -> التأكد من الحفاظ على الصلاحيات المطلوبة.
4. اختبار حجم التوكن للمستخدم الأدمن.

## ملاحظة ختامية
أستطيع تحضير باتش جاهز للتطبيق يتضمن التغييرات الآتية: تقييد CORS، إصلاح إضافة دور في التوكن، وتحسين AuthorizationHandler، ثم تشغيل build والتحقق. أخبرني إن رغبت بإنشاء ملف التغيرات وتطبيقها. 