using ClosedXML.Excel;
using ERPSystem.Application.Accounting.FinancialReports;
using ERPSystem.Application.Accounting.Settings.Commands;
using ERPSystem.Application.Accounting.Settings.Queries;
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
    public async Task<IActionResult> GetTrialBalance([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var result = await _mediator.Send(new GetTrialBalanceQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId
            });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("income-statement")]
    public async Task<IActionResult> GetIncomeStatement([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var result = await _mediator.Send(new GetIncomeStatementQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId
            });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("balance-sheet")]
    public async Task<IActionResult> GetBalanceSheet([FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var result = await _mediator.Send(new GetBalanceSheetQuery
            {
                ToDate = toDate,
                CostCenterId = costCenterId
            });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("revenue-expense")]
    public async Task<IActionResult> GetRevenueExpense([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var result = await _mediator.Send(new GetRevenueExpenseQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId
            });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("settings")]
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
    public async Task<IActionResult> ExportTrialBalanceExcel([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var data = await _mediator.Send(new GetTrialBalanceQuery { FromDate = fromDate, ToDate = toDate, CostCenterId = costCenterId });
            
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

            worksheet.Columns().AdjustToContents();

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
    public async Task<IActionResult> ExportIncomeStatementExcel([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var data = await _mediator.Send(new GetIncomeStatementQuery { FromDate = fromDate, ToDate = toDate, CostCenterId = costCenterId });
            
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

            worksheet.Columns().AdjustToContents();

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
    public async Task<IActionResult> ExportBalanceSheetExcel([FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        try
        {
            var data = await _mediator.Send(new GetBalanceSheetQuery { ToDate = toDate, CostCenterId = costCenterId });
            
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

            worksheet.Columns().AdjustToContents();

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
}
