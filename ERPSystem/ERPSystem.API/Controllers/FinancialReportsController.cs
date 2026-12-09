using ClosedXML.Excel;
using ERPSystem.Application.Accounting.AccountStatements;
using ERPSystem.Application.Accounting.FinancialReports;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Accounting.Settings.Commands;
using ERPSystem.Application.Accounting.Settings.Queries;
using ERPSystem.Application.Common.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FinancialReportsController : ControllerBase
{
    private readonly IMediator _mediator;

    public FinancialReportsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("trial-balance")]
    [Authorize(Policy = "Reports.TrialBalance")]
    public async Task<IActionResult> GetTrialBalance([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var result = await _mediator.Send(new GetTrialBalanceQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("income-statement")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> GetIncomeStatement([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var result = await _mediator.Send(new GetIncomeStatementQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("balance-sheet")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> GetBalanceSheet([FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var result = await _mediator.Send(new GetBalanceSheetQuery
            {
                ToDate = toDate,
                CostCenterId = costCenterId,
                UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("revenue-expense")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> GetRevenueExpense([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var result = await _mediator.Send(new GetRevenueExpenseQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("settings")]
    [Authorize(Policy = "Settings.View")]
    public async Task<IActionResult> GetSettings()
    {
        try
        {
            var result = await _mediator.Send(new GetAccountingSettingsQuery());
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPut("settings")]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> UpdateSettings([FromBody] UpdateAccountingSettingsCommand command)
    {
        try
        {
            var result = await _mediator.Send(command);
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("trial-balance/excel")]
    [Authorize(Policy = "Reports.TrialBalance")]
    public async Task<IActionResult> ExportTrialBalanceExcel([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var data = await _mediator.Send(new GetTrialBalanceQuery { FromDate = fromDate, ToDate = toDate, CostCenterId = costCenterId, UserId = User.IsSystemAdmin() ? null : User.GetUserIdString() });
            
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("ميزان المراجعة");
            worksheet.RightToLeft = true;

            // Title
            worksheet.Cell(1, 1).Value = "ميزان المراجعة";
            worksheet.Cell(1, 1).Style.Font.FontSize = 16;
            worksheet.Cell(1, 1).Style.Font.Bold = true;
            worksheet.Cell(2, 1).Value = $"من تاريخ: {fromDate:yyyy/MM/dd} إلى تاريخ: {toDate:yyyy/MM/dd}";
            worksheet.Cell(2, 1).Style.Font.Italic = true;

            // Headers
            worksheet.Cell(4, 1).Value = "رمز الحساب";
            worksheet.Cell(4, 2).Value = "اسم الحساب";
            worksheet.Cell(4, 3).Value = "الافتتاحي - مدين";
            worksheet.Cell(4, 4).Value = "الافتتاحي - دائن";
            worksheet.Cell(4, 5).Value = "حركة الفترة - مدين";
            worksheet.Cell(4, 6).Value = "حركة الفترة - دائن";
            worksheet.Cell(4, 7).Value = "الختامي - مدين";
            worksheet.Cell(4, 8).Value = "الختامي - دائن";

            var headerRange = worksheet.Range("A4:H4");
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#3f51b5");
            headerRange.Style.Font.FontColor = XLColor.White;
            headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            int rowIdx = 5;
            foreach (var line in data.Lines)
            {
                var cellCode = worksheet.Cell(rowIdx, 1);
                var cellName = worksheet.Cell(rowIdx, 2);
                
                cellCode.Value = line.AccountCode;
                cellName.Value = line.AccountNameAr;
                worksheet.Cell(rowIdx, 3).Value = line.OpeningDebit;
                worksheet.Cell(rowIdx, 4).Value = line.OpeningCredit;
                worksheet.Cell(rowIdx, 5).Value = line.PeriodDebit;
                worksheet.Cell(rowIdx, 6).Value = line.PeriodCredit;
                worksheet.Cell(rowIdx, 7).Value = line.ClosingDebit;
                worksheet.Cell(rowIdx, 8).Value = line.ClosingCredit;

                // Format numbers
                for (int col = 3; col <= 8; col++)
                {
                    worksheet.Cell(rowIdx, col).Style.NumberFormat.Format = "#,##0.00";
                }

                if (line.IsSummary)
                {
                    worksheet.Range($"A{rowIdx}:H{rowIdx}").Style.Font.Bold = true;
                    worksheet.Range($"A{rowIdx}:H{rowIdx}").Style.Fill.BackgroundColor = XLColor.FromHtml("#f5f5f5");
                }
                else
                {
                    // Indent leaf accounts slightly for visual hierarchy
                    cellName.Style.Alignment.Indent = line.Level - 1;
                }

                rowIdx++;
            }

            // Totals Row
            worksheet.Cell(rowIdx, 1).Value = "الإجمالي";
            worksheet.Cell(rowIdx, 3).Value = data.TotalOpeningDebit;
            worksheet.Cell(rowIdx, 4).Value = data.TotalOpeningCredit;
            worksheet.Cell(rowIdx, 5).Value = data.TotalPeriodDebit;
            worksheet.Cell(rowIdx, 6).Value = data.TotalPeriodCredit;
            worksheet.Cell(rowIdx, 7).Value = data.TotalClosingDebit;
            worksheet.Cell(rowIdx, 8).Value = data.TotalClosingCredit;

            for (int col = 3; col <= 8; col++)
            {
                worksheet.Cell(rowIdx, col).Style.NumberFormat.Format = "#,##0.00";
            }

            var totalRange = worksheet.Range($"A{rowIdx}:H{rowIdx}");
            totalRange.Style.Font.Bold = true;
            totalRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#e0e0e0");
            totalRange.Style.Border.TopBorder = XLBorderStyleValues.Double;
            totalRange.Style.Border.BottomBorder = XLBorderStyleValues.Double;

            worksheet.Columns().AdjustToContents(1, 50);

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            var content = stream.ToArray();
            return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"TrialBalance_{fromDate:yyyyMMdd}_{toDate:yyyyMMdd}.xlsx");
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("income-statement/excel")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> ExportIncomeStatementExcel([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var data = await _mediator.Send(new GetIncomeStatementQuery { FromDate = fromDate, ToDate = toDate, CostCenterId = costCenterId, UserId = User.IsSystemAdmin() ? null : User.GetUserIdString() });
            
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("قائمة الدخل");
            worksheet.RightToLeft = true;

            // Title
            worksheet.Cell(1, 1).Value = "قائمة الدخل";
            worksheet.Cell(1, 1).Style.Font.FontSize = 16;
            worksheet.Cell(1, 1).Style.Font.Bold = true;
            worksheet.Cell(2, 1).Value = $"من تاريخ: {fromDate:yyyy/MM/dd} إلى تاريخ: {toDate:yyyy/MM/dd}";
            worksheet.Cell(2, 1).Style.Font.Italic = true;

            int rowIdx = 4;
            foreach (var section in data.Sections)
            {
                // Section header
                worksheet.Cell(rowIdx, 1).Value = section.TitleAr;
                worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
                worksheet.Cell(rowIdx, 1).Style.Font.FontSize = 12;
                worksheet.Range($"A{rowIdx}:B{rowIdx}").Merge().Style.Fill.BackgroundColor = XLColor.FromHtml("#e8eaf6");
                rowIdx++;

                // Items
                foreach (var item in section.Items)
                {
                    worksheet.Cell(rowIdx, 1).Value = $"{item.AccountCode} - {item.AccountNameAr}";
                    worksheet.Cell(rowIdx, 2).Value = item.Balance;
                    worksheet.Cell(rowIdx, 2).Style.NumberFormat.Format = "#,##0.00";
                    rowIdx++;
                }

                // Section Total
                worksheet.Cell(rowIdx, 1).Value = $"إجمالي {section.TitleAr}";
                worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
                worksheet.Cell(rowIdx, 2).Value = section.Total;
                worksheet.Cell(rowIdx, 2).Style.Font.Bold = true;
                worksheet.Cell(rowIdx, 2).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Range($"A{rowIdx}:B{rowIdx}").Style.Border.BottomBorder = XLBorderStyleValues.Thin;
                rowIdx += 2;
            }

            // Summary Totals
            worksheet.Cell(rowIdx, 1).Value = "مجمل الربح";
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 2).Value = data.GrossProfit;
            worksheet.Cell(rowIdx, 2).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 2).Style.NumberFormat.Format = "#,##0.00";
            rowIdx++;

            worksheet.Cell(rowIdx, 1).Value = "الربح التشغيلي";
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 2).Value = data.OperatingIncome;
            worksheet.Cell(rowIdx, 2).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 2).Style.NumberFormat.Format = "#,##0.00";
            rowIdx++;

            worksheet.Cell(rowIdx, 1).Value = "صافي الربح / (الخسارة)";
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 1).Style.Font.FontSize = 13;
            worksheet.Cell(rowIdx, 2).Value = data.NetIncome;
            worksheet.Cell(rowIdx, 2).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 2).Style.Font.FontSize = 13;
            worksheet.Cell(rowIdx, 2).Style.NumberFormat.Format = "#,##0.00";
            worksheet.Range($"A{rowIdx}:B{rowIdx}").Style.Fill.BackgroundColor = data.NetIncome >= 0 ? XLColor.FromHtml("#e8f5e9") : XLColor.FromHtml("#ffebee");
            worksheet.Range($"A{rowIdx}:B{rowIdx}").Style.Border.TopBorder = XLBorderStyleValues.Thin;
            worksheet.Range($"A{rowIdx}:B{rowIdx}").Style.Border.BottomBorder = XLBorderStyleValues.Double;

            worksheet.Columns().AdjustToContents(1, 50);

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            var content = stream.ToArray();
            return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"IncomeStatement_{fromDate:yyyyMMdd}_{toDate:yyyyMMdd}.xlsx");
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("balance-sheet/excel")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> ExportBalanceSheetExcel([FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var data = await _mediator.Send(new GetBalanceSheetQuery { ToDate = toDate, CostCenterId = costCenterId, UserId = User.IsSystemAdmin() ? null : User.GetUserIdString() });
            
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("الميزانية العمومية");
            worksheet.RightToLeft = true;

            // Title
            worksheet.Cell(1, 1).Value = "الميزانية العمومية";
            worksheet.Cell(1, 1).Style.Font.FontSize = 16;
            worksheet.Cell(1, 1).Style.Font.Bold = true;
            worksheet.Cell(2, 1).Value = $"كما في تاريخ: {toDate:yyyy/MM/dd}";
            worksheet.Cell(2, 1).Style.Font.Italic = true;

            // Headers
            worksheet.Cell(4, 1).Value = "رمز الحساب";
            worksheet.Cell(4, 2).Value = "اسم الحساب";
            worksheet.Cell(4, 3).Value = "الرصيد";

            var headerRange = worksheet.Range("A4:C4");
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#3f51b5");
            headerRange.Style.Font.FontColor = XLColor.White;
            headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            int rowIdx = 5;

            // 1. Assets Section
            worksheet.Cell(rowIdx, 1).Value = "الأصول";
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 1).Style.Font.FontSize = 12;
            worksheet.Range($"A{rowIdx}:C{rowIdx}").Merge().Style.Fill.BackgroundColor = XLColor.FromHtml("#e8eaf6");
            rowIdx++;

            foreach (var item in data.Assets)
            {
                var cellCode = worksheet.Cell(rowIdx, 1);
                var cellName = worksheet.Cell(rowIdx, 2);
                cellCode.Value = item.AccountCode;
                cellName.Value = item.AccountNameAr;
                worksheet.Cell(rowIdx, 3).Value = item.Balance;
                worksheet.Cell(rowIdx, 3).Style.NumberFormat.Format = "#,##0.00";

                if (item.IsSummary)
                {
                    worksheet.Range($"A{rowIdx}:C{rowIdx}").Style.Font.Bold = true;
                }
                else
                {
                    cellName.Style.Alignment.Indent = item.Level - 1;
                }
                rowIdx++;
            }

            worksheet.Cell(rowIdx, 1).Value = "إجمالي الأصول";
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 3).Value = data.TotalAssets;
            worksheet.Cell(rowIdx, 3).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 3).Style.NumberFormat.Format = "#,##0.00";
            worksheet.Range($"A{rowIdx}:C{rowIdx}").Style.Fill.BackgroundColor = XLColor.FromHtml("#cfd8dc");
            worksheet.Range($"A{rowIdx}:C{rowIdx}").Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            rowIdx += 2;

            // 2. Liabilities Section
            worksheet.Cell(rowIdx, 1).Value = "الالتزامات (الخصوم)";
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 1).Style.Font.FontSize = 12;
            worksheet.Range($"A{rowIdx}:C{rowIdx}").Merge().Style.Fill.BackgroundColor = XLColor.FromHtml("#e8eaf6");
            rowIdx++;

            foreach (var item in data.Liabilities)
            {
                var cellCode = worksheet.Cell(rowIdx, 1);
                var cellName = worksheet.Cell(rowIdx, 2);
                cellCode.Value = item.AccountCode;
                cellName.Value = item.AccountNameAr;
                worksheet.Cell(rowIdx, 3).Value = item.Balance;
                worksheet.Cell(rowIdx, 3).Style.NumberFormat.Format = "#,##0.00";

                if (item.IsSummary)
                {
                    worksheet.Range($"A{rowIdx}:C{rowIdx}").Style.Font.Bold = true;
                }
                else
                {
                    cellName.Style.Alignment.Indent = item.Level - 1;
                }
                rowIdx++;
            }

            worksheet.Cell(rowIdx, 1).Value = "إجمالي الالتزامات";
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 3).Value = data.TotalLiabilities;
            worksheet.Cell(rowIdx, 3).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 3).Style.NumberFormat.Format = "#,##0.00";
            worksheet.Range($"A{rowIdx}:C{rowIdx}").Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            rowIdx += 2;

            // 3. Equity Section
            worksheet.Cell(rowIdx, 1).Value = "حقوق الملكية";
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 1).Style.Font.FontSize = 12;
            worksheet.Range($"A{rowIdx}:C{rowIdx}").Merge().Style.Fill.BackgroundColor = XLColor.FromHtml("#e8eaf6");
            rowIdx++;

            foreach (var item in data.Equity)
            {
                var cellCode = worksheet.Cell(rowIdx, 1);
                var cellName = worksheet.Cell(rowIdx, 2);
                cellCode.Value = item.AccountCode;
                cellName.Value = item.AccountNameAr;
                worksheet.Cell(rowIdx, 3).Value = item.Balance;
                worksheet.Cell(rowIdx, 3).Style.NumberFormat.Format = "#,##0.00";

                if (item.IsSummary)
                {
                    worksheet.Range($"A{rowIdx}:C{rowIdx}").Style.Font.Bold = true;
                }
                else
                {
                    cellName.Style.Alignment.Indent = item.Level - 1;
                }
                rowIdx++;
            }

            // Current Period Net Income row
            worksheet.Cell(rowIdx, 2).Value = "صافي ربح / (خسارة) الفترة الحالية";
            worksheet.Cell(rowIdx, 2).Style.Font.Italic = true;
            worksheet.Cell(rowIdx, 3).Value = data.CurrentPeriodNetIncome;
            worksheet.Cell(rowIdx, 3).Style.NumberFormat.Format = "#,##0.00";
            rowIdx++;

            worksheet.Cell(rowIdx, 1).Value = "إجمالي حقوق الملكية";
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 3).Value = data.TotalEquity;
            worksheet.Cell(rowIdx, 3).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 3).Style.NumberFormat.Format = "#,##0.00";
            worksheet.Range($"A{rowIdx}:C{rowIdx}").Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            rowIdx += 2;

            // Total Liabilities & Equity row
            worksheet.Cell(rowIdx, 1).Value = "إجمالي الالتزامات وحقوق الملكية";
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 1).Style.Font.FontSize = 12;
            worksheet.Cell(rowIdx, 3).Value = data.TotalLiabilitiesAndEquity;
            worksheet.Cell(rowIdx, 3).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 3).Style.Font.FontSize = 12;
            worksheet.Cell(rowIdx, 3).Style.NumberFormat.Format = "#,##0.00";

            var totalLiabEquityRange = worksheet.Range($"A{rowIdx}:C{rowIdx}");
            totalLiabEquityRange.Style.Font.Bold = true;
            totalLiabEquityRange.Style.Fill.BackgroundColor = data.IsBalanced ? XLColor.FromHtml("#e8f5e9") : XLColor.FromHtml("#ffebee");
            totalLiabEquityRange.Style.Border.TopBorder = XLBorderStyleValues.Thin;
            totalLiabEquityRange.Style.Border.BottomBorder = XLBorderStyleValues.Double;

            worksheet.Columns().AdjustToContents(1, 50);

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            var content = stream.ToArray();
            return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"BalanceSheet_{toDate:yyyyMMdd}.xlsx");
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("recalculate-party-balances")]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> RecalculatePartyBalances()
    {
        try
        {
            var res = await _mediator.Send(new RecalculatePartyBalancesCommand());
            return Ok(res);
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("cash-flow")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> GetCashFlow([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var result = await _mediator.Send(new GetCashFlowStatementQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });
            return Ok(result);
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("cash-flow/excel")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> ExportCashFlowExcel([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var data = await _mediator.Send(new GetCashFlowStatementQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });

            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("التدفقات النقدية");
            ws.RightToLeft = true;
            ws.Cell(1, 1).Value = "قائمة التدفقات النقدية";
            ws.Range(1, 1, 1, 3).Merge().Style.Font.Bold = true;
            ws.Cell(2, 1).Value = $"من {fromDate:yyyy/MM/dd} إلى {toDate:yyyy/MM/dd}";

            int r = 4;
            void WriteSection(CashFlowSection sec)
            {
                ws.Cell(r, 1).Value = sec.TitleAr;
                ws.Range(r, 1, r, 3).Merge().Style.Font.Bold = true;
                ws.Range(r, 1, r, 3).Style.Fill.BackgroundColor = XLColor.LightGray;
                r++;
                foreach (var item in sec.Items)
                {
                    ws.Cell(r, 1).Value = item.AccountCode;
                    ws.Cell(r, 2).Value = item.Description;
                    ws.Cell(r, 3).Value = item.Amount;
                    ws.Cell(r, 3).Style.NumberFormat.Format = "#,##0.00";
                    r++;
                }
                ws.Cell(r, 2).Value = $"صافي {sec.TitleAr}";
                ws.Cell(r, 2).Style.Font.Bold = true;
                ws.Cell(r, 3).Value = sec.Total;
                ws.Cell(r, 3).Style.Font.Bold = true;
                r += 2;
            }

            WriteSection(data.OperatingActivities);
            WriteSection(data.InvestingActivities);
            WriteSection(data.FinancingActivities);

            ws.Cell(r, 2).Value = "صافي التدفق النقدي للفترة"; ws.Cell(r, 3).Value = data.NetCashFlow; r++;
            ws.Cell(r, 2).Value = "رصيد النقدية أول الفترة"; ws.Cell(r, 3).Value = data.OpeningCashBalance; r++;
            ws.Cell(r, 2).Value = "رصيد النقدية آخر الفترة"; ws.Cell(r, 3).Value = data.ClosingCashBalance;

            ws.Columns().AdjustToContents(1, 50);
            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"CashFlow_{toDate:yyyyMMdd}.xlsx");
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("equity-changes")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> GetEquityChanges([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var result = await _mediator.Send(new GetEquityChangesQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });
            return Ok(result);
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("equity-changes/excel")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> ExportEquityChangesExcel([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var data = await _mediator.Send(new GetEquityChangesQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });

            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("التغيرات في حقوق الملكية");
            ws.RightToLeft = true;
            ws.Cell(1, 1).Value = "قائمة التغيرات في حقوق الملكية";
            ws.Range(1, 1, 1, 6).Merge().Style.Font.Bold = true;

            var headers = new[] { "رمز الحساب", "البند / الحساب", "رصيد أول الفترة", "إضافات", "تخفيضات / مسحوبات", "رصيد آخر الفترة" };
            for (int c = 0; c < headers.Length; c++)
            {
                ws.Cell(3, c + 1).Value = headers[c];
                ws.Cell(3, c + 1).Style.Font.Bold = true;
            }

            int r = 4;
            foreach (var row in data.Rows)
            {
                ws.Cell(r, 1).Value = row.AccountCode;
                ws.Cell(r, 2).Value = row.AccountNameAr;
                ws.Cell(r, 3).Value = row.OpeningBalance;
                ws.Cell(r, 4).Value = row.Additions;
                ws.Cell(r, 5).Value = row.Deductions;
                ws.Cell(r, 6).Value = row.ClosingBalance;
                r++;
            }
            if (data.CurrentPeriodNetIncome != 0)
            {
                ws.Cell(r, 2).Value = "صافي ربح / (خسارة) الفترة الحالية (غير مرحّل)";
                ws.Cell(r, 4).Value = data.CurrentPeriodNetIncome > 0 ? data.CurrentPeriodNetIncome : 0;
                ws.Cell(r, 5).Value = data.CurrentPeriodNetIncome < 0 ? Math.Abs(data.CurrentPeriodNetIncome) : 0;
                ws.Cell(r, 6).Value = data.CurrentPeriodNetIncome;
                r++;
            }
            ws.Cell(r, 2).Value = "الإجمالي";
            ws.Cell(r, 3).Value = data.TotalOpeningBalance;
            ws.Cell(r, 4).Value = data.TotalAdditions;
            ws.Cell(r, 5).Value = data.TotalDeductions;
            ws.Cell(r, 6).Value = data.TotalClosingBalance;
            ws.Range(r, 1, r, 6).Style.Font.Bold = true;

            ws.Columns().AdjustToContents(1, 50);
            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"EquityChanges_{toDate:yyyyMMdd}.xlsx");
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("summary-statement")]
    [Authorize(Policy = "Reports.AccountStatement")]
    public async Task<IActionResult> GetSummaryStatement(
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? parentAccountId = null,
        [FromQuery] int? costCenterId = null,
        [FromQuery] bool includeZeroBalance = false)
    {
        try
        {
            var result = await _mediator.Send(new GetSummaryAccountStatementQuery
            {
                ParentAccountId = parentAccountId,
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                IncludeZeroBalance = includeZeroBalance,
                CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });
            return Ok(result);
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("summary-statement/excel")]
    [Authorize(Policy = "Reports.AccountStatement")]
    public async Task<IActionResult> ExportSummaryStatementExcel(
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? parentAccountId = null,
        [FromQuery] int? costCenterId = null,
        [FromQuery] bool includeZeroBalance = false)
    {
        try
        {
            var data = await _mediator.Send(new GetSummaryAccountStatementQuery
            {
                ParentAccountId = parentAccountId,
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                IncludeZeroBalance = includeZeroBalance,
                CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });

            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("كشف حساب إجمالي");
            ws.RightToLeft = true;
            ws.Cell(1, 1).Value = "كشف حساب إجمالي";
            ws.Range(1, 1, 1, 7).Merge().Style.Font.Bold = true;

            var headers = new[] { "رمز الحساب", "اسم الحساب", "عدد الحركات", "رصيد افتتاحي", "حركة مدين", "حركة دائن", "رصيد ختامي" };
            for (int c = 0; c < headers.Length; c++)
            {
                ws.Cell(3, c + 1).Value = headers[c];
                ws.Cell(3, c + 1).Style.Font.Bold = true;
            }

            int r = 4;
            foreach (var row in data.Rows)
            {
                ws.Cell(r, 1).Value = row.AccountCode;
                ws.Cell(r, 2).Value = row.AccountNameAr;
                ws.Cell(r, 3).Value = row.MovementCount;
                ws.Cell(r, 4).Value = row.OpeningBalance;
                ws.Cell(r, 5).Value = row.PeriodDebit;
                ws.Cell(r, 6).Value = row.PeriodCredit;
                ws.Cell(r, 7).Value = row.ClosingBalance;
                r++;
            }

            ws.Columns().AdjustToContents(1, 50);
            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"SummaryStatement_{toDate:yyyyMMdd}.xlsx");
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("cost-center-statement")]
    [Authorize(Policy = "Reports.AccountStatement")]
    public async Task<IActionResult> PostCostCenterStatement([FromBody] GetMultiAccountCostCenterStatementQuery query)
    {
        try
        {
            query.CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString();
            var result = await _mediator.Send(query);
            return Ok(result);
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("cost-center-statement/excel")]
    [Authorize(Policy = "Reports.AccountStatement")]
    public async Task<IActionResult> ExportCostCenterStatementExcel([FromBody] GetMultiAccountCostCenterStatementQuery query)
    {
        try
        {
            query.CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString();
            var data = await _mediator.Send(query);

            using var workbook = new XLWorkbook();
            var ws1 = workbook.Worksheets.Add("ملخص الحسابات");
            ws1.RightToLeft = true;
            ws1.Cell(1, 1).Value = $"كشف مركز تكلفة: {data.CostCenterCode} - {data.CostCenterNameAr}";
            ws1.Range(1, 1, 1, 7).Merge().Style.Font.Bold = true;

            var h1 = new[] { "رمز الحساب", "اسم الحساب", "الحركات", "افتتاحي", "مدين", "دائن", "ختامي" };
            for (int c = 0; c < h1.Length; c++) { ws1.Cell(3, c + 1).Value = h1[c]; ws1.Cell(3, c + 1).Style.Font.Bold = true; }
            int r1 = 4;
            foreach (var s in data.AccountSummaries)
            {
                ws1.Cell(r1, 1).Value = s.AccountCode;
                ws1.Cell(r1, 2).Value = s.AccountNameAr;
                ws1.Cell(r1, 3).Value = s.LineCount;
                ws1.Cell(r1, 4).Value = s.OpeningBalance;
                ws1.Cell(r1, 5).Value = s.PeriodDebit;
                ws1.Cell(r1, 6).Value = s.PeriodCredit;
                ws1.Cell(r1, 7).Value = s.ClosingBalance;
                r1++;
            }
            ws1.Columns().AdjustToContents(1, 50);

            var ws2 = workbook.Worksheets.Add("الحركات التفصيلية");
            ws2.RightToLeft = true;
            var h2 = new[] { "التاريخ", "القيد", "الحساب", "المركز", "المصدر", "البيان", "مدين", "دائن", "الرصيد" };
            for (int c = 0; c < h2.Length; c++) { ws2.Cell(1, c + 1).Value = h2[c]; ws2.Cell(1, c + 1).Style.Font.Bold = true; }
            int r2 = 2;
            foreach (var l in data.Lines)
            {
                ws2.Cell(r2, 1).Value = l.Date.ToString("yyyy/MM/dd");
                ws2.Cell(r2, 2).Value = l.EntryNumber;
                ws2.Cell(r2, 3).Value = $"{l.AccountCode} - {l.AccountNameAr}";
                ws2.Cell(r2, 4).Value = l.CostCenterName;
                ws2.Cell(r2, 5).Value = l.Source;
                ws2.Cell(r2, 6).Value = l.Description;
                ws2.Cell(r2, 7).Value = l.Debit;
                ws2.Cell(r2, 8).Value = l.Credit;
                ws2.Cell(r2, 9).Value = l.RunningBalance;
                r2++;
            }
            ws2.Columns().AdjustToContents(1, 50);

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"CostCenter_{data.CostCenterCode}_{data.ToDate:yyyyMMdd}.xlsx");
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("reconcile-subledger")]
    [Authorize(Policy = "Reports.TrialBalance")]
    public async Task<IActionResult> ReconcileSubledger([FromQuery] DateTime? asOfDate = null, [FromQuery] bool onlyDiscrepancies = true)
    {
        try
        {
            var result = await _mediator.Send(new GetSubledgerReconciliationQuery
            {
                AsOfDate = asOfDate ?? DateTime.Today,
                OnlyDiscrepancies = onlyDiscrepancies
            });
            return Ok(result);
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("vat-return")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> GetVatReturn([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate)
    {
        try
        {
            var result = await _mediator.Send(new GetVatReturnQuery { FromDate = fromDate, ToDate = toDate });
            return Ok(result);
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("vat-return/excel")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> ExportVatReturnExcel([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate)
    {
        try
        {
            var data = await _mediator.Send(new GetVatReturnQuery { FromDate = fromDate, ToDate = toDate });
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("إقرار ضريبة القيمة المضافة");
            ws.RightToLeft = true;
            ws.Cell(1, 1).Value = $"تقرير إقرار ضريبة القيمة المضافة من {fromDate:yyyy/MM/dd} إلى {toDate:yyyy/MM/dd}";
            ws.Range(1, 1, 1, 4).Merge().Style.Font.Bold = true;

            var headers = new[] { "البند", "عدد المستندات", "المبلغ الخاضع للضريبة", "قيمة الضريبة" };
            for (int c = 0; c < headers.Length; c++)
            {
                ws.Cell(3, c + 1).Value = headers[c];
                ws.Cell(3, c + 1).Style.Font.Bold = true;
            }

            int r = 4;
            foreach (var row in data.OutputVatRows.Concat(data.InputVatRows))
            {
                ws.Cell(r, 1).Value = row.Category;
                ws.Cell(r, 2).Value = row.DocumentCount;
                ws.Cell(r, 3).Value = row.TaxableAmount;
                ws.Cell(r, 4).Value = row.VatAmount;
                r++;
            }

            r++;
            ws.Cell(r, 1).Value = "إجمالي ضريبة المخرجات";
            ws.Cell(r, 4).Value = data.TotalOutputVat;
            r++;
            ws.Cell(r, 1).Value = "إجمالي ضريبة المدخلات";
            ws.Cell(r, 4).Value = data.TotalInputVat;
            r++;
            ws.Cell(r, 1).Value = "صافي الضريبة المستحقة (المخرجات - المدخلات)";
            ws.Cell(r, 4).Value = data.NetVatPayable;
            ws.Row(r).Style.Font.Bold = true;

            ws.Columns().AdjustToContents(1, 50);
            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"VAT_Return_{toDate:yyyyMMdd}.xlsx");
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
