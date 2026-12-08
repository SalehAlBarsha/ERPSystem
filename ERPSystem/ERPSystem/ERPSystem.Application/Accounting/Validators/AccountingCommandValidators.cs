using ERPSystem.Application.Accounting.Accounts.Commands;
using ERPSystem.Application.Accounting.CostCenters;
using ERPSystem.Application.Accounting.Customers;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.Vendors;
using ERPSystem.Application.Accounting.Vouchers.Commands;
using FluentValidation;

namespace ERPSystem.Application.Accounting.Validators;

public class CreateJournalEntryCommandValidator : AbstractValidator<CreateJournalEntryCommand>
{
    public CreateJournalEntryCommandValidator()
    {
        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("البيان العام للقيد مطلوب.")
            .MaximumLength(500).WithMessage("البيان العام يجب ألا يتجاوز 500 حرف.");

        RuleFor(x => x.ExchangeRate)
            .GreaterThan(0).WithMessage("سعر الصرف يجب أن يكون أكبر من صفر.");

        RuleFor(x => x.Lines)
            .NotNull().WithMessage("سطور القيد مطلوبة.")
            .Must(lines => lines != null && lines.Count >= 2)
            .WithMessage("القيد يجب أن يحتوي على سطرين على الأقل.");

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.AccountId).GreaterThan(0).WithMessage("الحساب مطلوب في كل سطر.");
            line.RuleFor(l => l.DebitAmount).GreaterThanOrEqualTo(0).WithMessage("مبلغ المدين لا يمكن أن يكون سالباً.");
            line.RuleFor(l => l.CreditAmount).GreaterThanOrEqualTo(0).WithMessage("مبلغ الدائن لا يمكن أن يكون سالباً.");
            line.RuleFor(l => l)
                .Must(l => (l.DebitAmount > 0) ^ (l.CreditAmount > 0))
                .WithMessage("كل سطر يجب أن يحتوي على مبلغ مدين أو دائن فقط وأكبر من صفر.");
            line.RuleFor(l => l)
                .Must(l => !(l.CustomerId.HasValue && l.VendorId.HasValue))
                .WithMessage("لا يمكن ربط السطر بعميل ومورد في نفس الوقت.");
        });

        RuleFor(x => x.Lines)
            .Must(lines => lines == null || lines.Count < 2 || lines.Sum(l => l.DebitAmount) == lines.Sum(l => l.CreditAmount))
            .WithMessage("القيد غير متوازن: إجمالي المدين يجب أن يساوي إجمالي الدائن.");
    }
}

public class UpdateJournalEntryCommandValidator : AbstractValidator<UpdateJournalEntryCommand>
{
    public UpdateJournalEntryCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0).WithMessage("معرّف القيد غير صالح.");

        RuleFor(x => x.Description)
            .NotEmpty().When(x => !x.IsCostCenterDistribution)
            .WithMessage("البيان العام للقيد مطلوب.")
            .MaximumLength(500).WithMessage("البيان العام يجب ألا يتجاوز 500 حرف.");

        RuleFor(x => x.Lines)
            .NotNull().WithMessage("سطور القيد مطلوبة.")
            .Must(lines => lines != null && lines.Count >= 2)
            .WithMessage("القيد يجب أن يحتوي على سطرين على الأقل.");

        RuleFor(x => x.Lines)
            .Must(lines => lines == null || lines.Count < 2 || lines.Sum(l => l.DebitAmount) == lines.Sum(l => l.CreditAmount))
            .WithMessage("القيد غير متوازن: إجمالي المدين يجب أن يساوي إجمالي الدائن.");
    }
}

public class CreateVoucherCommandValidator : AbstractValidator<CreateVoucherCommand>
{
    public CreateVoucherCommandValidator()
    {
        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("البيان العام للسند مطلوب.")
            .MaximumLength(500).WithMessage("البيان العام يجب ألا يتجاوز 500 حرف.");

        RuleFor(x => x.TotalAmount)
            .GreaterThan(0).WithMessage("إجمالي مبلغ السند يجب أن يكون أكبر من صفر.");

        RuleFor(x => x.Lines)
            .NotEmpty().WithMessage("يجب إضافة سطر واحد على الأقل في السند.");

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.AccountId).GreaterThan(0).WithMessage("الحساب مطلوب في كل سطر.");
            line.RuleFor(l => l.Amount).GreaterThan(0).WithMessage("مبلغ السطر يجب أن يكون أكبر من صفر.");
            line.RuleFor(l => l)
                .Must(l => !(l.CustomerId.HasValue && l.VendorId.HasValue))
                .WithMessage("لا يمكن ربط السطر بعميل ومورد في نفس الوقت.");
        });
    }
}

public class CreateAccountCommandValidator : AbstractValidator<CreateAccountCommand>
{
    public CreateAccountCommandValidator()
    {
        RuleFor(x => x.AccountCode)
            .NotEmpty().WithMessage("رمز الحساب مطلوب.")
            .MaximumLength(50).WithMessage("رمز الحساب يجب ألا يتجاوز 50 حرفاً.");

        RuleFor(x => x.AccountNameAr)
            .NotEmpty().WithMessage("اسم الحساب بالعربية مطلوب.")
            .MaximumLength(200).WithMessage("اسم الحساب يجب ألا يتجاوز 200 حرف.");
    }
}

public class CreateCostCenterCommandValidator : AbstractValidator<CreateCostCenterCommand>
{
    public CreateCostCenterCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("رمز مركز التكلفة مطلوب.")
            .MaximumLength(50).WithMessage("رمز مركز التكلفة يجب ألا يتجاوز 50 حرفاً.");

        RuleFor(x => x.NameAr)
            .NotEmpty().WithMessage("اسم مركز التكلفة بالعربية مطلوب.")
            .MaximumLength(200).WithMessage("اسم مركز التكلفة يجب ألا يتجاوز 200 حرف.");
    }
}

public class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(x => x.NameAr)
            .NotEmpty().WithMessage("اسم العميل بالعربية مطلوب.")
            .MaximumLength(200).WithMessage("اسم العميل يجب ألا يتجاوز 200 حرف.");

        RuleFor(x => x.CreditLimit)
            .GreaterThanOrEqualTo(0).WithMessage("الحد الائتماني لا يمكن أن يكون سالباً.");

        RuleFor(x => x.Points)
            .GreaterThanOrEqualTo(0).WithMessage("نقاط الولاء لا يمكن أن تكون سالبة.");
    }
}

public class CreateVendorCommandValidator : AbstractValidator<CreateVendorCommand>
{
    public CreateVendorCommandValidator()
    {
        RuleFor(x => x.NameAr)
            .NotEmpty().WithMessage("اسم المورد بالعربية مطلوب.")
            .MaximumLength(200).WithMessage("اسم المورد يجب ألا يتجاوز 200 حرف.");
    }
}
