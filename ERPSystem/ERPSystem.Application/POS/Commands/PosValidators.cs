using ERPSystem.Domain.POS.Enums;
using FluentValidation;
using System.Linq;

namespace ERPSystem.Application.POS.Commands;

// ========================================================
// 1. التحقق من مدخلات إعدادات نقطة البيع
// ========================================================
public class CreatePosConfigCommandValidator : AbstractValidator<CreatePosConfigCommand>
{
    public CreatePosConfigCommandValidator()
    {
        RuleFor(c => c.Code)
            .NotEmpty().WithMessage("كود نقطة البيع مطلوب.")
            .MaximumLength(50).WithMessage("كود نقطة البيع لا يمكن أن يتجاوز 50 حرفاً.");

        RuleFor(c => c.NameAr)
            .NotEmpty().WithMessage("الاسم العربي لنقطة البيع مطلوب.")
            .MaximumLength(150).WithMessage("الاسم العربي لا يمكن أن يتجاوز 150 حرفاً.");

        RuleFor(c => c.DefaultWarehouseId)
            .GreaterThan(0).WithMessage("المستودع الافتراضي غير صالح.");

        RuleFor(c => c.DefaultPriceListId)
            .GreaterThan(0).WithMessage("قائمة الأسعار الافتراضية غير صالحة.");

        RuleFor(c => c.CashPaymentMethodId)
            .GreaterThan(0).WithMessage("طريقة الدفع النقدية الافتراضية غير صالحة.");

        RuleFor(c => c.RevenueAccountId)
            .NotNull().When(c => !c.BranchId.HasValue).WithMessage("حساب الإيرادات مطلوب عند عدم تحديد فرع.")
            .GreaterThan(0).When(c => c.RevenueAccountId.HasValue).WithMessage("حساب الإيرادات غير صالح.");

        RuleFor(c => c.CostOfGoodsAccountId)
            .NotNull().When(c => !c.BranchId.HasValue).WithMessage("حساب تكلفة البضاعة المباعة مطلوب عند عدم تحديد فرع.")
            .GreaterThan(0).When(c => c.CostOfGoodsAccountId.HasValue).WithMessage("حساب تكلفة البضاعة المباعة غير صالح.");

        RuleFor(c => c.InventoryAccountId)
            .NotNull().When(c => !c.BranchId.HasValue).WithMessage("حساب المخزون مطلوب عند عدم تحديد فرع.")
            .GreaterThan(0).When(c => c.InventoryAccountId.HasValue).WithMessage("حساب المخزون غير صالح.");

        RuleFor(c => c.TaxRate)
            .GreaterThanOrEqualTo(0).WithMessage("نسبة الضريبة لا يمكن أن تكون سالبة.");

        RuleFor(c => c.RefundDaysLimit)
            .GreaterThanOrEqualTo(0).WithMessage("حد أيام الإرجاع لا يمكن أن يكون سالباً.");

        RuleFor(c => c.AllowedWarehouseIds)
            .NotEmpty().WithMessage("يجب تحديد مستودع واحد على الأقل مسموح به.")
            .Must((cmd, list) => list.Contains(cmd.DefaultWarehouseId))
            .WithMessage("يجب أن يحتوي المستودع الافتراضي ضمن المستودعات المسموح بها.");

        RuleFor(c => c.AllowedPaymentMethods)
            .NotEmpty().WithMessage("يجب تحديد طريقة دفع واحدة على الأقل مسموح بها.")
            .Must((cmd, list) => list.Any(pm => pm.PaymentMethodId == cmd.CashPaymentMethodId))
            .WithMessage("يجب أن تحتوي طريقة الدفع الافتراضية ضمن طرق الدفع المسموح بها.");
    }
}

public class UpdatePosConfigCommandValidator : AbstractValidator<UpdatePosConfigCommand>
{
    public UpdatePosConfigCommandValidator()
    {
        RuleFor(c => c.Id)
            .GreaterThan(0).WithMessage("معرف نقطة البيع غير صالح.");

        RuleFor(c => c.Code)
            .NotEmpty().WithMessage("كود نقطة البيع مطلوب.")
            .MaximumLength(50).WithMessage("كود نقطة البيع لا يمكن أن يتجاوز 50 حرفاً.");

        RuleFor(c => c.NameAr)
            .NotEmpty().WithMessage("الاسم العربي لنقطة البيع مطلوب.")
            .MaximumLength(150).WithMessage("الاسم العربي لا يمكن أن يتجاوز 150 حرفاً.");

        RuleFor(c => c.DefaultWarehouseId)
            .GreaterThan(0).WithMessage("المستودع الافتراضي غير صالح.");

        RuleFor(c => c.DefaultPriceListId)
            .GreaterThan(0).WithMessage("قائمة الأسعار الافتراضية غير صالحة.");

        RuleFor(c => c.CashPaymentMethodId)
            .GreaterThan(0).WithMessage("طريقة الدفع النقدية الافتراضية غير صالحة.");

        RuleFor(c => c.RevenueAccountId)
            .NotNull().When(c => !c.BranchId.HasValue).WithMessage("حساب الإيرادات مطلوب عند عدم تحديد فرع.")
            .GreaterThan(0).When(c => c.RevenueAccountId.HasValue).WithMessage("حساب الإيرادات غير صالح.");

        RuleFor(c => c.CostOfGoodsAccountId)
            .NotNull().When(c => !c.BranchId.HasValue).WithMessage("حساب تكلفة البضاعة المباعة مطلوب عند عدم تحديد فرع.")
            .GreaterThan(0).When(c => c.CostOfGoodsAccountId.HasValue).WithMessage("حساب تكلفة البضاعة المباعة غير صالح.");

        RuleFor(c => c.InventoryAccountId)
            .NotNull().When(c => !c.BranchId.HasValue).WithMessage("حساب المخزون مطلوب عند عدم تحديد فرع.")
            .GreaterThan(0).When(c => c.InventoryAccountId.HasValue).WithMessage("حساب المخزون غير صالح.");

        RuleFor(c => c.TaxRate)
            .GreaterThanOrEqualTo(0).WithMessage("نسبة الضريبة لا يمكن أن تكون سالبة.");

        RuleFor(c => c.RefundDaysLimit)
            .GreaterThanOrEqualTo(0).WithMessage("حد أيام الإرجاع لا يمكن أن يكون سالباً.");

        RuleFor(c => c.AllowedWarehouseIds)
            .NotEmpty().WithMessage("يجب تحديد مستودع واحد على الأقل مسموح به.")
            .Must((cmd, list) => list.Contains(cmd.DefaultWarehouseId))
            .WithMessage("يجب أن يحتوي المستودع الافتراضي ضمن المستودعات المسموح بها.");

        RuleFor(c => c.AllowedPaymentMethods)
            .NotEmpty().WithMessage("يجب تحديد طريقة دفع واحدة على الأقل مسموح بها.")
            .Must((cmd, list) => list.Any(pm => pm.PaymentMethodId == cmd.CashPaymentMethodId))
            .WithMessage("يجب أن تحتوي طريقة الدفع الافتراضية ضمن طرق الدفع المسموح بها.");
    }
}

// ========================================================
// 2. التحقق من مدخلات الوردية (الفتح والإغلاق)
// ========================================================
public class OpenSessionCommandValidator : AbstractValidator<OpenSessionCommand>
{
    public OpenSessionCommandValidator()
    {
        RuleFor(s => s.PosConfigId)
            .GreaterThan(0).WithMessage("يجب تحديد نقطة البيع لفتح الوردية.");

        RuleFor(s => s.OpenedByUserId)
            .GreaterThan(0).WithMessage("يجب تحديد الكاشير لفتح الوردية.");

        RuleFor(s => s.OpeningBalance)
            .GreaterThanOrEqualTo(0).WithMessage("العهدة الافتتاحية لا يمكن أن تكون سالبة.");
    }
}

public class SoftCloseSessionCommandValidator : AbstractValidator<SoftCloseSessionCommand>
{
    public SoftCloseSessionCommandValidator()
    {
        RuleFor(s => s.SessionId)
            .GreaterThan(0).WithMessage("معرف الوردية غير صالح.");

        RuleFor(s => s.ClosingBalance)
            .GreaterThanOrEqualTo(0).WithMessage("الرصيد الفعلي الفعلي عند الجرد لا يمكن أن يكون سالباً.");
    }
}

public class HardCloseSessionCommandValidator : AbstractValidator<HardCloseSessionCommand>
{
    public HardCloseSessionCommandValidator()
    {
        RuleFor(s => s.SessionId)
            .GreaterThan(0).WithMessage("معرف الوردية غير صالح.");

        RuleFor(s => s.ClosedByUserId)
            .GreaterThan(0).WithMessage("معرف مشرف الإغلاق غير صالح.");
    }
}

// ========================================================
// 3. التحقق من مدخلات الفواتير والمرتجع
// ========================================================
public class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(o => o.SessionId)
            .GreaterThan(0).WithMessage("معرف الوردية مطلوب لتسجيل الفاتورة.");

        RuleFor(o => o.SubTotal)
            .GreaterThanOrEqualTo(0).WithMessage("إجمالي البنود لا يمكن أن يكون سالباً.");

        RuleFor(o => o.TotalAmount)
            .GreaterThanOrEqualTo(0).WithMessage("المبلغ النهائي للفاتورة لا يمكن أن يكون سالباً.");

        RuleFor(o => o.Lines)
            .NotEmpty().WithMessage("يجب إضافة بند واحد على الأقل للفاتورة.");

        RuleForEach(o => o.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ItemId)
                .GreaterThan(0).WithMessage("معرف الصنف غير صالح.");
            line.RuleFor(l => l.Quantity)
                .GreaterThan(0).WithMessage("الكمية يجب أن تكون أكبر من الصفر.");
            line.RuleFor(l => l.UnitPrice)
                .GreaterThanOrEqualTo(0).WithMessage("سعر الوحدة لا يمكن أن يكون سالباً.");
            line.RuleFor(l => l.LineTotal)
                .GreaterThanOrEqualTo(0).WithMessage("إجمالي البند لا يمكن أن يكون سالباً.");
        });

        RuleFor(o => o.Payments)
            .NotEmpty()
            .When(o => o.Type != PosOrderType.CreditSale && o.PaidAmount > 0)
            .WithMessage("يجب إضافة طريقة دفع واحدة على الأقل لتسوية الفاتورة.");

        RuleForEach(o => o.Payments).ChildRules(pay =>
        {
            pay.RuleFor(p => p.PaymentMethodId)
                .GreaterThan(0).WithMessage("طريقة الدفع غير صالحة.");
            pay.RuleFor(p => p.Amount)
                .GreaterThan(0).WithMessage("المبلغ المدفوع يجب أن يكون أكبر من الصفر.");
        });
    }
}

public class CreateRefundOrderCommandValidator : AbstractValidator<CreateRefundOrderCommand>
{
    public CreateRefundOrderCommandValidator()
    {
        RuleFor(o => o.SessionId)
            .GreaterThan(0).WithMessage("معرف الوردية مطلوب لتسجيل المرتجع.");

        RuleFor(o => o.OriginalOrderId)
            .GreaterThan(0).WithMessage("معرف الفاتورة الأصلية مطلوب لتنفيذ المرتجع.");

        RuleFor(o => o.TotalAmount)
            .GreaterThanOrEqualTo(0).WithMessage("المبلغ النهائي للمرتجع لا يمكن أن يكون سالباً.");

        RuleFor(o => o.Lines)
            .NotEmpty().WithMessage("يجب إضافة بند مرتجع واحد على الأقل.");

        RuleForEach(o => o.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ItemId)
                .GreaterThan(0).WithMessage("معرف الصنف غير صالح.");
            line.RuleFor(l => l.Quantity)
                .GreaterThan(0).WithMessage("الكمية المرتجعة يجب أن تكون أكبر من الصفر.");
            line.RuleFor(l => l.UnitPrice)
                .GreaterThanOrEqualTo(0).WithMessage("سعر الوحدة المرتجعة لا يمكن أن يكون سالباً.");
        });

        RuleFor(o => o.Payments)
            .NotEmpty()
            .When(o => o.PaidAmount > 0)
            .WithMessage("يجب إضافة طريقة دفع لرد المبلغ للعميل.");

        RuleForEach(o => o.Payments).ChildRules(pay =>
        {
            pay.RuleFor(p => p.PaymentMethodId)
                .GreaterThan(0).WithMessage("طريقة الدفع غير صالحة.");
            pay.RuleFor(p => p.Amount)
                .GreaterThan(0).WithMessage("مبلغ الرد يجب أن يكون أكبر من الصفر.");
        });
    }
}

// ========================================================
// 4. التحقق من مدخلات الخزينة والتحصيل
// ========================================================
public class RecordCashMovementCommandValidator : AbstractValidator<RecordCashMovementCommand>
{
    public RecordCashMovementCommandValidator()
    {
        RuleFor(m => m.SessionId)
            .GreaterThan(0).WithMessage("معرف الوردية مطلوب.");

        RuleFor(m => m.Amount)
            .GreaterThan(0).WithMessage("مبلغ الحركة النقدية يجب أن يكون أكبر من الصفر.");

        RuleFor(m => m.Reason)
            .NotEmpty().WithMessage("سبب الحركة النقدية مطلوب.")
            .MaximumLength(250).WithMessage("السبب لا يمكن أن يتجاوز 250 حرفاً.");

        RuleFor(m => m.PerformedByUserId)
            .GreaterThan(0).WithMessage("معرف الموظف القائم بالحركة مطلوب.");
    }
}

public class CollectDebtCommandValidator : AbstractValidator<CollectDebtCommand>
{
    public CollectDebtCommandValidator()
    {
        RuleFor(c => c.SessionId)
            .GreaterThan(0).WithMessage("معرف الوردية مطلوب لتحصيل الدين.");

        RuleFor(c => c.CustomerId)
            .GreaterThan(0).WithMessage("العميل المراد تحصيل الدين منه مطلوب.");

        RuleFor(c => c.PaymentMethodId)
            .GreaterThan(0).WithMessage("يجب اختيار طريقة تحصيل الديون.");

        RuleFor(c => c.Amount)
            .GreaterThan(0).WithMessage("قيمة التحصيل يجب أن تكون أكبر من الصفر.");
    }
}

// ========================================================
// 5. التحقق من العمليات الأخرى المفقودة
// ========================================================
public class ProcessPaymentCommandValidator : AbstractValidator<ProcessPaymentCommand>
{
    public ProcessPaymentCommandValidator()
    {
        RuleFor(c => c.OrderId)
            .GreaterThan(0).WithMessage("معرف الفاتورة مطلوب.");

        RuleFor(c => c.PaymentMethodId)
            .GreaterThan(0).WithMessage("طريقة الدفع غير صالحة.");

        RuleFor(c => c.Amount)
            .GreaterThan(0).WithMessage("مبلغ السداد يجب أن يكون أكبر من الصفر.");
    }
}

public class SyncOfflineOrdersCommandValidator : AbstractValidator<SyncOfflineOrdersCommand>
{
    public SyncOfflineOrdersCommandValidator()
    {
        RuleFor(c => c.SessionId)
            .GreaterThan(0).WithMessage("معرف الوردية مطلوب للمزامنة.");

        RuleFor(c => c.Orders)
            .NotEmpty().WithMessage("قائمة الفواتير للمزامنة لا يمكن أن تكون فارغة.");
    }
}

public class RecordCashDropCommandValidator : AbstractValidator<RecordCashDropCommand>
{
    public RecordCashDropCommandValidator()
    {
        RuleFor(c => c.SessionId)
            .GreaterThan(0).WithMessage("معرف الوردية مطلوب.");

        RuleFor(c => c.Amount)
            .GreaterThan(0).WithMessage("مبلغ التوريد يجب أن يكون أكبر من الصفر.");

        RuleFor(c => c.PerformedByUserId)
            .GreaterThan(0).WithMessage("معرف الموظف مطلوب.");
    }
}
