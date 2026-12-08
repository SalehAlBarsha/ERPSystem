using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries;

public class RecurringTemplateLineInput
{
    public int AccountId { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Description { get; set; }
    public int? CostCenterId { get; set; }
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
}

public class RecurringTemplateLineDto
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Description { get; set; }
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }
}

public class RecurringTemplateDto
{
    public int Id { get; set; }
    public string TemplateName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ReferencePrefix { get; set; }
    public RecurringFrequency Frequency { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime NextRunDate { get; set; }
    public DateTime? EndDate { get; set; }
    public DateTime? LastRunDate { get; set; }
    public bool AutoPost { get; set; }
    public bool IsActive { get; set; }
    public decimal TotalAmount { get; set; }
    public List<RecurringTemplateLineDto> Lines { get; set; } = new();
}

public class RunRecurringResult
{
    public int GeneratedCount { get; set; }
    public List<string> EntryNumbers { get; set; } = new();
    public string Message { get; set; } = string.Empty;
}

public class GetRecurringJournalTemplatesQuery : IRequest<List<RecurringTemplateDto>> { }

public class GetRecurringJournalTemplatesQueryHandler : IRequestHandler<GetRecurringJournalTemplatesQuery, List<RecurringTemplateDto>>
{
    private readonly IERPDbContext _context;
    public GetRecurringJournalTemplatesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<RecurringTemplateDto>> Handle(GetRecurringJournalTemplatesQuery request, CancellationToken cancellationToken)
    {
        return await _context.RecurringJournalTemplates
            .AsNoTracking()
            .Include(t => t.Lines).ThenInclude(l => l.Account)
            .Include(t => t.Lines).ThenInclude(l => l.CostCenter)
            .OrderByDescending(t => t.IsActive).ThenBy(t => t.NextRunDate)
            .Select(t => new RecurringTemplateDto
            {
                Id = t.Id,
                TemplateName = t.TemplateName,
                Description = t.Description,
                ReferencePrefix = t.ReferencePrefix,
                Frequency = t.Frequency,
                StartDate = t.StartDate,
                NextRunDate = t.NextRunDate,
                EndDate = t.EndDate,
                LastRunDate = t.LastRunDate,
                AutoPost = t.AutoPost,
                IsActive = t.IsActive,
                TotalAmount = t.Lines.Sum(l => l.DebitAmount),
                Lines = t.Lines.OrderBy(l => l.LineOrder).Select(l => new RecurringTemplateLineDto
                {
                    Id = l.Id,
                    AccountId = l.AccountId,
                    AccountCode = l.Account.AccountCode,
                    AccountNameAr = l.Account.AccountNameAr,
                    DebitAmount = l.DebitAmount,
                    CreditAmount = l.CreditAmount,
                    Description = l.Description,
                    CostCenterId = l.CostCenterId,
                    CostCenterName = l.CostCenter != null ? l.CostCenter.NameAr : null
                }).ToList()
            }).ToListAsync(cancellationToken);
    }
}

public class CreateRecurringJournalTemplateCommand : IRequest<int>
{
    public string TemplateName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ReferencePrefix { get; set; }
    public RecurringFrequency Frequency { get; set; } = RecurringFrequency.Monthly;
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime? EndDate { get; set; }
    public bool AutoPost { get; set; }
    public List<RecurringTemplateLineInput> Lines { get; set; } = new();
}

public class CreateRecurringJournalTemplateCommandHandler : IRequestHandler<CreateRecurringJournalTemplateCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateRecurringJournalTemplateCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateRecurringJournalTemplateCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.TemplateName) || string.IsNullOrWhiteSpace(request.Description))
            throw new Exception("اسم القالب والبيان مطلوبان.");
        if (request.Lines == null || request.Lines.Count < 2)
            throw new Exception("القيد المتكرر يجب أن يحتوي على سطرين على الأقل.");

        decimal dr = request.Lines.Sum(l => l.DebitAmount);
        decimal cr = request.Lines.Sum(l => l.CreditAmount);
        if (dr != cr || dr <= 0)
            throw new Exception("سطور القيد المتكرر غير متوازنة أو إجماليها صفر.");

        var baseCurr = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية.");

        int ord = 1;
        var tpl = new RecurringJournalTemplate
        {
            TemplateName = request.TemplateName.Trim(),
            Description = request.Description.Trim(),
            ReferencePrefix = request.ReferencePrefix?.Trim() ?? "REC-",
            Frequency = request.Frequency,
            StartDate = request.StartDate.Date,
            NextRunDate = request.StartDate.Date,
            EndDate = request.EndDate?.Date,
            CurrencyId = baseCurr.Id,
            ExchangeRate = 1m,
            AutoPost = request.AutoPost,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            Lines = request.Lines.Select(l => new RecurringJournalTemplateLine
            {
                AccountId = l.AccountId,
                DebitAmount = l.DebitAmount,
                CreditAmount = l.CreditAmount,
                Description = l.Description?.Trim(),
                CostCenterId = l.CostCenterId,
                CustomerId = l.CustomerId,
                VendorId = l.VendorId,
                LineOrder = ord++
            }).ToList()
        };

        _context.RecurringJournalTemplates.Add(tpl);
        await _context.SaveChangesAsync(cancellationToken);
        return tpl.Id;
    }
}

public class RunRecurringJournalsCommand : IRequest<RunRecurringResult>
{
    public int? TemplateId { get; set; }
    public DateTime AsOfDate { get; set; } = DateTime.Today;
}

public class RunRecurringJournalsCommandHandler : IRequestHandler<RunRecurringJournalsCommand, RunRecurringResult>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public RunRecurringJournalsCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<RunRecurringResult> Handle(RunRecurringJournalsCommand request, CancellationToken cancellationToken)
    {
        var asOf = request.AsOfDate.Date;
        var q = _context.RecurringJournalTemplates
            .Include(t => t.Lines)
            .Where(t => t.IsActive);

        if (request.TemplateId.HasValue)
            q = q.Where(t => t.Id == request.TemplateId.Value);
        else
            q = q.Where(t => t.NextRunDate <= asOf);

        var templates = await q.ToListAsync(cancellationToken);
        if (!templates.Any())
        {
            return new RunRecurringResult { Message = "لا توجد قوالب قيود مستحقة للتوليد." };
        }

        var baseCurr = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية.");

        var result = new RunRecurringResult();

        foreach (var tpl in templates)
        {
            var runDate = request.TemplateId.HasValue && tpl.NextRunDate > asOf ? asOf : tpl.NextRunDate;
            var period = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, runDate, cancellationToken);
            var entryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);

            var je = new JournalEntry
            {
                EntryNumber = entryNumber,
                EntryDate = runDate,
                Description = $"{tpl.Description} ({tpl.TemplateName})",
                Reference = $"{(string.IsNullOrWhiteSpace(tpl.ReferencePrefix) ? "REC-" : tpl.ReferencePrefix)}{runDate:yyyyMMdd}",
                Status = tpl.AutoPost ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
                PostedAt = tpl.AutoPost ? DateTime.UtcNow : null,
                PostedBy = tpl.AutoPost ? (_currentUserService?.Username ?? "System") : null,
                CreatedAt = DateTime.UtcNow,
                CurrencyId = tpl.CurrencyId ?? baseCurr.Id,
                ExchangeRate = tpl.ExchangeRate > 0 ? tpl.ExchangeRate : 1m,
                FiscalPeriodId = period.Id,
                Lines = tpl.Lines.OrderBy(l => l.LineOrder).Select(l => new JournalEntryLine
                {
                    AccountId = l.AccountId,
                    DebitAmount = l.DebitAmount,
                    CreditAmount = l.CreditAmount,
                    BaseDebitAmount = Math.Round(l.DebitAmount * (tpl.ExchangeRate > 0 ? tpl.ExchangeRate : 1m), 4),
                    BaseCreditAmount = Math.Round(l.CreditAmount * (tpl.ExchangeRate > 0 ? tpl.ExchangeRate : 1m), 4),
                    CostCenterId = l.CostCenterId,
                    CustomerId = l.CustomerId,
                    VendorId = l.VendorId,
                    Description = string.IsNullOrWhiteSpace(l.Description) ? tpl.Description : l.Description,
                    LineOrder = l.LineOrder
                }).ToList()
            };

            _context.JournalEntries.Add(je);
            if (tpl.AutoPost)
            {
                await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, je, isReversal: false, "RecurringJournal", cancellationToken);
            }

            tpl.LastRunDate = runDate;
            tpl.NextRunDate = tpl.Frequency switch
            {
                RecurringFrequency.Monthly => runDate.AddMonths(1),
                RecurringFrequency.Quarterly => runDate.AddMonths(3),
                RecurringFrequency.SemiAnnual => runDate.AddMonths(6),
                RecurringFrequency.Annual => runDate.AddYears(1),
                _ => runDate.AddMonths(1)
            };
            if (tpl.EndDate.HasValue && tpl.NextRunDate > tpl.EndDate.Value.Date)
                tpl.IsActive = false;
            tpl.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            result.GeneratedCount++;
            result.EntryNumbers.Add(je.EntryNumber);
        }

        result.Message = $"تم توليد {result.GeneratedCount} قيد محاسبي بنجاح.";
        return result;
    }
}

public class ToggleRecurringTemplateCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class ToggleRecurringTemplateCommandHandler : IRequestHandler<ToggleRecurringTemplateCommand, bool>
{
    private readonly IERPDbContext _context;
    public ToggleRecurringTemplateCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(ToggleRecurringTemplateCommand request, CancellationToken cancellationToken)
    {
        var tpl = await _context.RecurringJournalTemplates.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            ?? throw new Exception("القالب غير موجود.");
        tpl.IsActive = !tpl.IsActive;
        tpl.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
