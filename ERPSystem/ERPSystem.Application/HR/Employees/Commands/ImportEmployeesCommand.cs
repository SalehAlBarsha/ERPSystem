using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Employees.Commands;

public class ImportEmployeesCommand : IRequest<ImportEmployeesResult>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ImportEmployeesResult
{
    public bool Success { get; set; }
    public int ImportedCount { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class ImportEmployeesCommandHandler : IRequestHandler<ImportEmployeesCommand, ImportEmployeesResult>
{
    private readonly IERPDbContext _context;

    public ImportEmployeesCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<ImportEmployeesResult> Handle(ImportEmployeesCommand request, CancellationToken cancellationToken)
    {
        var result = new ImportEmployeesResult { Success = true };

        if (request.FileContent == null || request.FileContent.Length == 0)
        {
            result.Success = false;
            result.Errors.Add("الملف فارغ أو غير صالح.");
            return result;
        }

        try
        {
            using var stream = new MemoryStream(request.FileContent);
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault();

            if (worksheet == null)
            {
                result.Success = false;
                result.Errors.Add("لا توجد أوراق عمل في ملف الإكسيل.");
                return result;
            }

            var rows = worksheet.RangeUsed().RowsUsed().Skip(1); // Skip header row
            int rowNumber = 1;
            
            // Prefetch necessary dictionaries for lookups
            var departments = await _context.Departments.AsNoTracking().ToDictionaryAsync(d => d.NameAr.Trim(), d => d.Id, cancellationToken);
            var positions = await _context.Positions.AsNoTracking().ToDictionaryAsync(p => p.TitleAr.Trim(), p => p.Id, cancellationToken);

            foreach (var row in rows)
            {
                rowNumber++;
                try
                {
                    string empNumber = row.Cell(1).GetString().Trim();
                    string firstNameAr = row.Cell(2).GetString().Trim();
                    string lastNameAr = row.Cell(3).GetString().Trim();
                    string firstNameEn = row.Cell(4).GetString().Trim();
                    string lastNameEn = row.Cell(5).GetString().Trim();
                    string departmentName = row.Cell(6).GetString().Trim();
                    string positionName = row.Cell(7).GetString().Trim();
                    string hireDateStr = row.Cell(8).GetString().Trim();
                    string basicSalaryStr = row.Cell(9).GetString().Trim();

                    if (string.IsNullOrEmpty(empNumber) || string.IsNullOrEmpty(firstNameAr) || string.IsNullOrEmpty(lastNameAr))
                    {
                        result.Errors.Add($"الصف {rowNumber}: يجب إدخال رقم الموظف والاسم الأول واسم العائلة (باللغة العربية).");
                        continue;
                    }

                    // Check if exists
                    bool exists = await _context.Employees.AnyAsync(e => e.EmployeeNumber == empNumber, cancellationToken);
                    if (exists)
                    {
                        result.Errors.Add($"الصف {rowNumber}: الموظف رقم {empNumber} موجود مسبقاً.");
                        continue;
                    }

                    int? deptId = null;
                    if (!string.IsNullOrEmpty(departmentName) && departments.TryGetValue(departmentName, out int dId))
                    {
                        deptId = dId;
                    }

                    int? posId = null;
                    if (!string.IsNullOrEmpty(positionName) && positions.TryGetValue(positionName, out int pId))
                    {
                        posId = pId;
                    }
                    
                    DateTime hireDate = DateTime.Today;
                    if (DateTime.TryParse(hireDateStr, out DateTime parsedDate))
                    {
                        hireDate = parsedDate;
                    }

                    decimal basicSalary = 0;
                    if (decimal.TryParse(basicSalaryStr, out decimal parsedSalary))
                    {
                        basicSalary = parsedSalary;
                    }

                    var newEmployee = new Employee
                    {
                        EmployeeNumber = empNumber,
                        FirstNameAr = firstNameAr,
                        LastNameAr = lastNameAr,
                        FirstNameEn = firstNameEn,
                        LastNameEn = lastNameEn,
                        DepartmentId = deptId,
                        PositionId = posId,
                        HireDate = hireDate,
                        BasicSalary = basicSalary,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.Employees.Add(newEmployee);
                    result.ImportedCount++;
                }
                catch (Exception ex)
                {
                    result.Errors.Add($"الصف {rowNumber}: حدث خطأ - {ex.Message}");
                }
            }

            if (result.ImportedCount > 0)
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            
            if (result.Errors.Any())
            {
                result.Success = false; // Partial success or failure
            }
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Errors.Add($"حدث خطأ أثناء معالجة الملف: {ex.Message}");
        }

        return result;
    }
}
