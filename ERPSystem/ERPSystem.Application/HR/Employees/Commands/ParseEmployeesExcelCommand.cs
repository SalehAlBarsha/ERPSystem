using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.HR.Employees.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Employees.Commands;

public class ParseEmployeesExcelCommand : IRequest<List<ParsedEmployeeDto>>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ParseEmployeesExcelCommandHandler : IRequestHandler<ParseEmployeesExcelCommand, List<ParsedEmployeeDto>>
{
    private readonly IERPDbContext _context;

    public ParseEmployeesExcelCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<ParsedEmployeeDto>> Handle(ParseEmployeesExcelCommand request, CancellationToken cancellationToken)
    {
        var result = new List<ParsedEmployeeDto>();

        if (request.FileContent == null || request.FileContent.Length == 0)
        {
            return result;
        }

        try
        {
            using var stream = new MemoryStream(request.FileContent);
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault();

            if (worksheet == null)
            {
                return result;
            }

            var rows = worksheet.RangeUsed().RowsUsed().Skip(1); // Skip header row
            
            // Prefetch lookups
            var existingEmpNumbers = await _context.Employees.Select(e => e.EmployeeNumber.Trim().ToLower()).ToListAsync(cancellationToken);
            var departments = await _context.Departments.Select(d => d.NameAr.Trim().ToLower()).ToListAsync(cancellationToken);
            var positions = await _context.Positions.Select(p => p.TitleAr.Trim().ToLower()).ToListAsync(cancellationToken);

            var seenEmpNumbersInExcel = new HashSet<string>();

            foreach (var row in rows)
            {
                var dto = new ParsedEmployeeDto();
                try
                {
                    dto.EmployeeNumber = row.Cell(1).GetString().Trim();
                    dto.FirstNameAr = row.Cell(2).GetString().Trim();
                    dto.LastNameAr = row.Cell(3).GetString().Trim();
                    dto.FirstNameEn = row.Cell(4).GetString().Trim();
                    dto.LastNameEn = row.Cell(5).GetString().Trim();
                    dto.DepartmentName = row.Cell(6).GetString().Trim();
                    dto.PositionName = row.Cell(7).GetString().Trim();
                    dto.HireDateStr = row.Cell(8).GetString().Trim();
                    dto.BasicSalaryStr = row.Cell(9).GetString().Trim();

                    // Validation
                    if (string.IsNullOrEmpty(dto.EmployeeNumber))
                    {
                        dto.ValidationErrors.Add("الرقم الوظيفي مطلوب.");
                        dto.IsValid = false;
                    }
                    else
                    {
                        var normEmpNum = dto.EmployeeNumber.ToLower();
                        if (existingEmpNumbers.Contains(normEmpNum))
                        {
                            dto.ValidationErrors.Add($"الرقم الوظيفي '{dto.EmployeeNumber}' موجود مسبقاً في النظام.");
                            dto.IsValid = false;
                        }
                        if (seenEmpNumbersInExcel.Contains(normEmpNum))
                        {
                            dto.ValidationErrors.Add($"الرقم الوظيفي '{dto.EmployeeNumber}' مكرر داخل ملف الإكسيل.");
                            dto.IsValid = false;
                        }
                        seenEmpNumbersInExcel.Add(normEmpNum);
                    }

                    if (string.IsNullOrEmpty(dto.FirstNameAr))
                    {
                        dto.ValidationErrors.Add("الاسم الأول (عربي) مطلوب.");
                        dto.IsValid = false;
                    }

                    if (string.IsNullOrEmpty(dto.LastNameAr))
                    {
                        dto.ValidationErrors.Add("اسم العائلة (عربي) مطلوب.");
                        dto.IsValid = false;
                    }

                    if (!string.IsNullOrEmpty(dto.DepartmentName) && !departments.Contains(dto.DepartmentName.ToLower()))
                    {
                        dto.ValidationErrors.Add($"تنبيه: القسم '{dto.DepartmentName}' غير موجود وسيتم تركه فارغاً.");
                    }

                    if (!string.IsNullOrEmpty(dto.PositionName) && !positions.Contains(dto.PositionName.ToLower()))
                    {
                        dto.ValidationErrors.Add($"تنبيه: المسمى الوظيفي '{dto.PositionName}' غير موجود وسيتم تركه فارغاً.");
                    }

                    if (!string.IsNullOrEmpty(dto.HireDateStr))
                    {
                        if (!DateTime.TryParse(dto.HireDateStr, out _))
                        {
                            dto.ValidationErrors.Add($"تنبيه: صيغة تاريخ التعيين '{dto.HireDateStr}' غير صالحة. سيتم تعيين تاريخ اليوم.");
                        }
                    }

                    if (!string.IsNullOrEmpty(dto.BasicSalaryStr))
                    {
                        if (!decimal.TryParse(dto.BasicSalaryStr, out _))
                        {
                            dto.ValidationErrors.Add($"تنبيه: قيمة الراتب الأساسي '{dto.BasicSalaryStr}' غير صالحة. سيتم تعيين القيمة 0.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    dto.ValidationErrors.Add($"حدث خطأ أثناء قراءة السطر: {ex.Message}");
                    dto.IsValid = false;
                }

                result.Add(dto);
            }
        }
        catch (Exception ex)
        {
            // Return empty list or what was parsed
        }

        return result;
    }
}
