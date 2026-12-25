using ClosedXML.Excel;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Application.Accounting.CostCenters.Commands;
using ERPSystem.Application.Accounting.Customers.Commands;
using ERPSystem.Application.Accounting.FiscalYears.Commands;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.JournalEntries.Services;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Accounting.Vendors.Commands;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ERPSystem.Tests.Accounting;

public class ExcelImportAndAuditFixesTests
{
    private static byte[] BuildWorkbook(Action<IXLWorksheet> populate)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Sheet1");
        populate(ws);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    [Fact]
    public async Task CostCenters_ExcelImport_CreatesParentAndChild_AndUpdatesExisting()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var file = BuildWorkbook(ws =>
        {
            ws.Cell(1, 1).Value = "رمز مركز التكلفة";
            ws.Cell(1, 2).Value = "الاسم (عربي)";
            ws.Cell(1, 3).Value = "الاسم (إنجليزي)";
            ws.Cell(1, 4).Value = "رمز المركز الأب";
            ws.Cell(1, 5).Value = "نشط؟";

            ws.Cell(2, 1).Value = "CC-NEW";
            ws.Cell(2, 2).Value = "المشاريع";
            ws.Cell(2, 3).Value = "Projects";
            ws.Cell(2, 4).Value = "";
            ws.Cell(2, 5).Value = "نعم";

            ws.Cell(3, 1).Value = "CC-NEW-1";
            ws.Cell(3, 2).Value = "مشروع 1";
            ws.Cell(3, 3).Value = "Project 1";
            ws.Cell(3, 4).Value = "CC-NEW";
            ws.Cell(3, 5).Value = "نعم";
        });

        var parser = new CostCentersExcelParser(ctx, NullLogger<CostCentersExcelParser>.Instance);
        var parsed = await new ParseCostCentersExcelCommandHandler(parser)
            .Handle(new ParseCostCentersExcelCommand { FileContent = file, FileName = "cc.xlsx" }, default);

        parsed.Should().HaveCount(2);
        parsed.All(x => x.IsValid).Should().BeTrue();

        var service = new CostCentersExcelImportService(ctx, NullLogger<CostCentersExcelImportService>.Instance);
        var result = await service.ImportAsync(parsed, "cc.xlsx", "tester");

        result.Success.Should().BeTrue();
        result.ImportedCount.Should().Be(2);

        var child = await ctx.CostCenters.Include(c => c.Parent).FirstAsync(c => c.Code == "CC-NEW-1");
        child.Parent!.Code.Should().Be("CC-NEW");
    }

    [Fact]
    public async Task Customers_ExcelImport_AutoGeneratesCode_AndResolvesCategoryAndAccount()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var file = BuildWorkbook(ws =>
        {
            ws.Cell(1, 1).Value = "الرمز";
            ws.Cell(1, 2).Value = "الاسم العربي";
            ws.Cell(1, 10).Value = "التصنيف";
            ws.Cell(1, 11).Value = "الحساب";
            ws.Cell(1, 12).Value = "الحد الائتماني";

            ws.Cell(2, 1).Value = "";
            ws.Cell(2, 2).Value = "عميل جديد من الإكسل";
            ws.Cell(2, 10).Value = "عملاء التجزئة";
            ws.Cell(2, 11).Value = "1104";
            ws.Cell(2, 12).Value = 5000;
        });

        var parser = new CustomersExcelParser(ctx, NullLogger<CustomersExcelParser>.Instance);
        var parsed = await new ParseCustomersExcelCommandHandler(parser)
            .Handle(new ParseCustomersExcelCommand { FileContent = file, FileName = "cust.xlsx" }, default);

        parsed.Should().ContainSingle(x => x.IsValid);

        var service = new CustomersExcelImportService(ctx, NullLogger<CustomersExcelImportService>.Instance);
        var result = await service.ImportAsync(parsed, "cust.xlsx", "tester");

        result.Success.Should().BeTrue();
        result.ImportedCount.Should().Be(1);

        var saved = await ctx.Customers.FirstAsync(c => c.NameAr == "عميل جديد من الإكسل");
        saved.Code.Should().StartWith("C");
        saved.CategoryId.Should().Be(1);
        saved.AccountId.Should().Be(1104);
        saved.CreditLimit.Should().Be(5000m);
    }

    [Fact]
    public async Task Vendors_ExcelImport_ImportsValidVendor()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var file = BuildWorkbook(ws =>
        {
            ws.Cell(1, 1).Value = "الرمز";
            ws.Cell(1, 2).Value = "الاسم العربي";
            ws.Cell(1, 8).Value = "التصنيف";
            ws.Cell(1, 9).Value = "الحساب";

            ws.Cell(2, 1).Value = "V000999";
            ws.Cell(2, 2).Value = "مورد إكسل";
            ws.Cell(2, 8).Value = "موردو الأجهزة";
            ws.Cell(2, 9).Value = "2101";
        });

        var parser = new VendorsExcelParser(ctx, NullLogger<VendorsExcelParser>.Instance);
        var parsed = await new ParseVendorsExcelCommandHandler(parser)
            .Handle(new ParseVendorsExcelCommand { FileContent = file, FileName = "vend.xlsx" }, default);

        parsed.Should().ContainSingle(x => x.IsValid);

        var service = new VendorsExcelImportService(ctx, NullLogger<VendorsExcelImportService>.Instance);
        var result = await service.ImportAsync(parsed, "vend.xlsx", "tester");

        result.Success.Should().BeTrue();
        result.ImportedCount.Should().Be(1);
        (await ctx.Vendors.AnyAsync(v => v.Code == "V000999")).Should().BeTrue();
    }

    [Fact]
    public async Task JournalEntries_ExcelImport_RejectsUnbalanced_AndImportsBalancedAsDraft()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();

        // 1. Unbalanced file should fail validation
        var unbalancedFile = BuildWorkbook(ws =>
        {
            ws.Cell(1, 1).Value = "المجموعة";
            ws.Cell(2, 1).Value = "G1";
            ws.Cell(2, 2).Value = "2026-02-10";
            ws.Cell(2, 3).Value = "قيد غير متوازن";
            ws.Cell(2, 7).Value = "5201";
            ws.Cell(2, 8).Value = 1000;
            ws.Cell(2, 9).Value = 0;

            ws.Cell(3, 1).Value = "G1";
            ws.Cell(3, 7).Value = "1101";
            ws.Cell(3, 8).Value = 0;
            ws.Cell(3, 9).Value = 900;
        });

        var parser = new JournalEntriesExcelParser(ctx, NullLogger<JournalEntriesExcelParser>.Instance);
        var unbalancedParsed = await new ParseJournalEntriesExcelCommandHandler(parser)
            .Handle(new ParseJournalEntriesExcelCommand { FileContent = unbalancedFile, FileName = "unbal.xlsx" }, default);
        unbalancedParsed.All(l => !l.IsValid).Should().BeTrue();

        // 2. Balanced file should import as Draft and then BulkPost cleanly
        var balancedFile = BuildWorkbook(ws =>
        {
            ws.Cell(1, 1).Value = "المجموعة";
            ws.Cell(2, 1).Value = "G1";
            ws.Cell(2, 2).Value = "2026-02-10";
            ws.Cell(2, 3).Value = "قيد إيجار من إكسل";
            ws.Cell(2, 7).Value = "5201";
            ws.Cell(2, 8).Value = 1500;
            ws.Cell(2, 9).Value = 0;
            ws.Cell(2, 11).Value = "CC-01";

            ws.Cell(3, 1).Value = "G1";
            ws.Cell(3, 7).Value = "1101";
            ws.Cell(3, 8).Value = 0;
            ws.Cell(3, 9).Value = 1500;
        });

        var balancedParsed = await new ParseJournalEntriesExcelCommandHandler(parser)
            .Handle(new ParseJournalEntriesExcelCommand { FileContent = balancedFile, FileName = "bal.xlsx" }, default);
        balancedParsed.All(l => l.IsValid).Should().BeTrue();

        var importService = new JournalEntriesExcelImportService(ctx, NullLogger<JournalEntriesExcelImportService>.Instance);
        var importRes = await importService.ImportAsync(balancedParsed, "bal.xlsx", "tester");
        importRes.Success.Should().BeTrue();
        importRes.ImportedCount.Should().Be(1);

        var draft = await ctx.JournalEntries.FirstAsync(j => j.Description == "قيد إيجار من إكسل");
        draft.Status.Should().Be(JournalEntryStatus.Draft);

        var bulkPostRes = await new BulkPostJournalEntriesCommandHandler(ctx)
            .Handle(new BulkPostJournalEntriesCommand { EntryIds = new List<int> { draft.Id } }, default);
        bulkPostRes.PostedCount.Should().Be(1);
        bulkPostRes.FailedCount.Should().Be(0);

        (await ctx.JournalEntries.FindAsync(draft.Id))!.Status.Should().Be(JournalEntryStatus.Posted);
    }

    [Fact]
    public async Task ReverseJournalEntry_RejectsMarkOriginalAsVoided_ToProtectGLBalance()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var entryId = await new CreateJournalEntryCommandHandler(ctx).Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 2, 15),
            Description = "قيد اختبار العكس",
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 5201, DebitAmount = 500, CreditAmount = 0 },
                new() { AccountId = 1101, DebitAmount = 0, CreditAmount = 500 }
            }
        }, default);

        await new PostJournalEntryCommandHandler(ctx).Handle(new PostJournalEntryCommand { Id = entryId }, default);

        var act = async () => await new ReverseJournalEntryCommandHandler(ctx).Handle(new ReverseJournalEntryCommand
        {
            Id = entryId,
            ReversalDate = new DateTime(2026, 2, 16),
            MarkOriginalAsVoided = true
        }, default);

        await act.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task ReopenFiscalYear_RemovesCarriedForwardOpeningBalancesInNextYear()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var entryId = await new CreateJournalEntryCommandHandler(ctx).Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2025, 6, 1),
            Description = "رأس مال 2025",
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1101, DebitAmount = 10000, CreditAmount = 0 },
                new() { AccountId = 3101, DebitAmount = 0, CreditAmount = 10000 }
            }
        }, default);
        await new PostJournalEntryCommandHandler(ctx).Handle(new PostJournalEntryCommand { Id = entryId }, default);

        await new CloseFiscalYearCommandHandler(ctx).Handle(new CloseFiscalYearCommand
        {
            FiscalYearId = 1,
            RetainedEarningsAccountId = 3102,
            CarryForwardBalances = true
        }, default);

        (await ctx.FiscalYearOpeningBalances.AnyAsync(ob => ob.FiscalYearId == 2)).Should().BeTrue();

        await new ReopenFiscalYearCommandHandler(ctx).Handle(new ReopenFiscalYearCommand { FiscalYearId = 1 }, default);

        (await ctx.FiscalYearOpeningBalances.AnyAsync(ob => ob.FiscalYearId == 2)).Should().BeFalse();
    }

    [Fact]
    public async Task JournalEntries_StreamingImporter_ImportsBalancedEntriesViaOpenXmlReader()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var fileBytes = BuildWorkbook(ws =>
        {
            ws.Cell(1, 1).Value = "رقم المجموعة / القيد";
            ws.Cell(1, 2).Value = "تاريخ القيد";
            ws.Cell(1, 3).Value = "البيان العام";
            ws.Cell(1, 7).Value = "رمز الحساب";
            ws.Cell(1, 8).Value = "مدين";
            ws.Cell(1, 9).Value = "دائن";

            ws.Cell(2, 1).Value = "G-100";
            ws.Cell(2, 2).Value = "2026-03-10";
            ws.Cell(2, 3).Value = "قيد تدفقي 1";
            ws.Cell(2, 7).Value = "5101";
            ws.Cell(2, 8).Value = 1200;
            ws.Cell(2, 9).Value = 0;

            ws.Cell(3, 1).Value = "G-100";
            ws.Cell(3, 7).Value = "1101";
            ws.Cell(3, 8).Value = 0;
            ws.Cell(3, 9).Value = 1200;
        });

        var tempFile = Path.Combine(Path.GetTempPath(), $"stream_je_{Guid.NewGuid():N}.xlsx");
        await File.WriteAllBytesAsync(tempFile, fileBytes);
        try
        {
            var importer = new StreamingJournalEntriesExcelImporter(
                ctx,
                NullLogger<StreamingJournalEntriesExcelImporter>.Instance);

            var status = await importer.ImportFromFileAsync(tempFile, "stream.xlsx", "tester");

            status.Success.Should().BeTrue();
            status.EntriesInserted.Should().Be(1);
            status.LinesInserted.Should().Be(2);
            status.ErrorCount.Should().Be(0);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task JournalEntries_StreamingImporter_AutoPost_And_BulkPostByFilter_Work()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var fileBytes = BuildWorkbook(ws =>
        {
            ws.Cell(1, 1).Value = "رقم المجموعة / القيد";
            ws.Cell(1, 2).Value = "تاريخ القيد";
            ws.Cell(1, 3).Value = "البيان العام";
            ws.Cell(1, 7).Value = "رمز الحساب";
            ws.Cell(1, 8).Value = "مدين";
            ws.Cell(1, 9).Value = "دائن";

            ws.Cell(2, 1).Value = "AUTO-1";
            ws.Cell(2, 2).Value = "2026-03-11";
            ws.Cell(2, 3).Value = "قيد مرحل تلقائياً";
            ws.Cell(2, 7).Value = "5101";
            ws.Cell(2, 8).Value = 500;
            ws.Cell(2, 9).Value = 0;

            ws.Cell(3, 1).Value = "AUTO-1";
            ws.Cell(3, 7).Value = "1101";
            ws.Cell(3, 8).Value = 0;
            ws.Cell(3, 9).Value = 500;
        });

        var tempFile = Path.Combine(Path.GetTempPath(), $"stream_autopost_{Guid.NewGuid():N}.xlsx");
        await File.WriteAllBytesAsync(tempFile, fileBytes);
        try
        {
            var importer = new StreamingJournalEntriesExcelImporter(
                ctx,
                NullLogger<StreamingJournalEntriesExcelImporter>.Instance);

            var status = await importer.ImportFromFileAsync(tempFile, "autopost.xlsx", "tester", autoPost: true);

            status.Success.Should().BeTrue();
            status.EntriesInserted.Should().Be(1);
            var posted = await ctx.JournalEntries.FirstAsync(j => j.Description == "قيد مرحل تلقائياً");
            posted.Status.Should().Be(JournalEntryStatus.Posted);
            posted.PostedBy.Should().Be("tester");
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }

        // Also verify BulkPostAllMatchingDrafts by date filter
        var draft = new JournalEntry
        {
            EntryNumber = "JE-DRAFT-TEST",
            EntryDate = new DateTime(2026, 3, 12),
            Description = "مسودة للترحيل الجماعي",
            Status = JournalEntryStatus.Draft,
            FiscalPeriodId = 1,
            CurrencyId = 1,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow,
            Lines = new List<JournalEntryLine>
            {
                new() { AccountId = 5101, DebitAmount = 200, BaseDebitAmount = 200, LineOrder = 1 },
                new() { AccountId = 1101, CreditAmount = 200, BaseCreditAmount = 200, LineOrder = 2 }
            }
        };
        ctx.JournalEntries.Add(draft);
        await ctx.SaveChangesAsync();

        var bulkRes = await new BulkPostJournalEntriesCommandHandler(ctx).Handle(
            new BulkPostJournalEntriesCommand
            {
                PostAllMatchingDrafts = true,
                FromDate = new DateTime(2026, 3, 12),
                ToDate = new DateTime(2026, 3, 12)
            },
            default);

        bulkRes.PostedCount.Should().Be(1);
        bulkRes.FailedCount.Should().Be(0);
    }

    [Fact]
    public void FastExcelExporter_ProducesValidReadableWorkbook()
    {
        var columns = new[]
        {
            new FastExcelColumn("رقم القيد", 16),
            new FastExcelColumn("البيان", 30),
            new FastExcelColumn("المبلغ", 16, true)
        };
        var rows = new List<object?[]>
        {
            new object?[] { "JE-000001", "قيد تجريبي", 1250.50m },
            new object?[] { "JE-000002", "قيد ثاني", 3000m }
        };

        var bytes = FastExcelExporter.BuildWorkbook("القيود", columns, rows, new[] { "تقرير تجريبي" });
        bytes.Length.Should().BeGreaterThan(500);

        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet("القيود");
        ws.Cell(1, 1).GetString().Should().Be("تقرير تجريبي");
        ws.Cell(3, 1).GetString().Should().Be("رقم القيد");
        ws.Cell(4, 1).GetString().Should().Be("JE-000001");
        ws.Cell(4, 3).GetDouble().Should().Be(1250.5);
    }

    [Fact]
    public async Task GetCurrentMaxJournalEntryNumber_IgnoresLongerNonNumericSuffixes()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        ctx.JournalEntries.Add(new JournalEntry
        {
            EntryNumber = "JE-000500",
            EntryDate = new DateTime(2026, 3, 1),
            Description = "قيد تسلسلي",
            Status = JournalEntryStatus.Draft,
            FiscalPeriodId = 1,
            CurrencyId = 1,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow
        });

        for (int i = 1; i <= 25; i++)
        {
            ctx.JournalEntries.Add(new JournalEntry
            {
                EntryNumber = $"JE-2026-SPECIAL-{i:D4}",
                EntryDate = new DateTime(2026, 3, 1),
                Description = "قيد مخصص",
                Status = JournalEntryStatus.Draft,
                FiscalPeriodId = 1,
                CurrencyId = 1,
                ExchangeRate = 1m,
                CreatedAt = DateTime.UtcNow
            });
        }
        await ctx.SaveChangesAsync();

        var maxNum = await AccountingTreeHelper.GetCurrentMaxJournalEntryNumberAsync(ctx);
        maxNum.Should().Be(500);

        var nextNum = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(ctx);
        nextNum.Should().Be("JE-000501");
    }

    [Fact]
    public void FastExcelExporter_EmitsCellReferences_ReadableByStreamingImporter()
    {
        var columns = new[]
        {
            new FastExcelColumn("رقم المجموعة", 14),
            new FastExcelColumn("التاريخ", 14),
            new FastExcelColumn("البيان", 24),
            new FastExcelColumn("المرجع", 12),
            new FastExcelColumn("العملة", 10),
            new FastExcelColumn("سعر الصرف", 10, true),
            new FastExcelColumn("الحساب", 12),
            new FastExcelColumn("مدين", 14, true),
            new FastExcelColumn("دائن", 14, true)
        };
        var rows = new List<object?[]>
        {
            new object?[] { "GRP-1", "2026-03-10", "اختبار", "", "", 1m, "5101", 250m, 0m },
            new object?[] { "GRP-1", "2026-03-10", "اختبار", "", "", 1m, "1101", 0m, 250m }
        };

        var bytes = FastExcelExporter.BuildWorkbook("القيود", columns, rows);
        using var doc = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(new MemoryStream(bytes), false);
        var wsPart = doc.WorkbookPart!.WorksheetParts.First();
        var cells = wsPart.Worksheet!.Descendants<DocumentFormat.OpenXml.Spreadsheet.Cell>().ToList();
        cells.Should().NotBeEmpty();
        cells.All(c => !string.IsNullOrEmpty(c.CellReference?.Value)).Should().BeTrue();
        cells.First().CellReference!.Value.Should().Be("A1");
    }

    [Fact]
    public async Task BulkPost_DoesNotLeaveFailedComplexEntryInPostedState()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        ctx.AccountingSettings.Add(new AccountingSettings
        {
            PartyBalanceSource = PartyBalanceSource.StoredLedger
        });

        var customer = new Customer
        {
            Code = "C-BULK-1",
            NameAr = "عميل اختبار الترحيل",
            AccountId = 1101,
            Balance = 0m,
            IsActive = true
        };
        ctx.Customers.Add(customer);
        await ctx.SaveChangesAsync();

        var invoice = new Domain.Sales.Entities.SalesInvoice
        {
            InvoiceNumber = "INV-BULK-1",
            InvoiceDate = new DateTime(2026, 3, 12),
            CustomerId = customer.Id,
            BranchId = 1,
            WarehouseId = 1,
            TotalAmount = 10m,
            RemainingAmount = 10m
        };
        ctx.SalesInvoices.Add(invoice);
        await ctx.SaveChangesAsync();

        var validDraft = new JournalEntry
        {
            EntryNumber = "JE-BULK-OK",
            EntryDate = new DateTime(2026, 3, 12),
            Description = "قيد سليم",
            Status = JournalEntryStatus.Draft,
            FiscalPeriodId = 1,
            CurrencyId = 1,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow,
            Lines = new List<JournalEntryLine>
            {
                new() { AccountId = 5101, DebitAmount = 100, BaseDebitAmount = 100, LineOrder = 1 },
                new() { AccountId = 1101, CreditAmount = 100, BaseCreditAmount = 100, LineOrder = 2 }
            }
        };

        var voucherDraft = new JournalEntry
        {
            EntryNumber = "JE-BULK-FAIL",
            EntryDate = new DateTime(2026, 3, 12),
            Description = "قيد سند معطل",
            Status = JournalEntryStatus.Draft,
            FiscalPeriodId = 1,
            CurrencyId = 1,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow,
            Lines = new List<JournalEntryLine>
            {
                new() { AccountId = 5101, DebitAmount = 100, BaseDebitAmount = 100, LineOrder = 1 },
                new() { AccountId = 1101, CreditAmount = 100, BaseCreditAmount = 100, CustomerId = customer.Id, LineOrder = 2 }
            }
        };
        ctx.JournalEntries.AddRange(validDraft, voucherDraft);
        await ctx.SaveChangesAsync();

        var voucher = new Voucher
        {
            VoucherNumber = "RV-FAIL-1",
            VoucherType = VoucherType.Receipt,
            VoucherDate = new DateTime(2026, 3, 12),
            Description = "سند للاختبار",
            AccountId = 1101,
            TotalAmount = 100m,
            CurrencyId = 1,
            ExchangeRate = 1m,
            JournalEntryId = voucherDraft.Id,
            Allocations = new List<VoucherAllocation>
            {
                new() { SalesInvoiceId = invoice.Id, AllocatedAmount = 100m, AllocationDate = new DateTime(2026, 3, 12) }
            }
        };
        ctx.Vouchers.Add(voucher);
        await ctx.SaveChangesAsync();

        var res = await new BulkPostJournalEntriesCommandHandler(ctx).Handle(
            new BulkPostJournalEntriesCommand { EntryIds = new List<int> { validDraft.Id, voucherDraft.Id } },
            default);

        res.PostedCount.Should().Be(1);
        res.FailedCount.Should().Be(1);

        ctx.ChangeTracker.Clear();
        (await ctx.JournalEntries.FindAsync(validDraft.Id))!.Status.Should().Be(JournalEntryStatus.Posted);
        (await ctx.JournalEntries.FindAsync(voucherDraft.Id))!.Status.Should().Be(JournalEntryStatus.Draft);
        (await ctx.Customers.FindAsync(customer.Id))!.Balance.Should().Be(0m);
        (await ctx.CustomerLedgers.CountAsync(cl => cl.CustomerId == customer.Id)).Should().Be(0);
    }
}
