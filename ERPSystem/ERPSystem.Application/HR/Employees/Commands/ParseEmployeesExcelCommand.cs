using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.HR.Employees.DTOs;
using ERPSystem.Application.Common.Excel;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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
    private readonly EmployeesExcelParser _parser;

    public ParseEmployeesExcelCommandHandler(EmployeesExcelParser parser)
    {
        _parser = parser;
    }

    public async Task<List<ParsedEmployeeDto>> Handle(ParseEmployeesExcelCommand request, CancellationToken cancellationToken)
    {
        var result = await _parser.ParseAsync(request.FileContent, request.FileName, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(result.GlobalError);
        }
        return result.Items;
    }
}

public class EmployeesExcelParser : ExcelParserBase<ParsedEmployeeDto>
{
    private readonly IERPDbContext _context;
    private Dictionary<string, EmployeeLookupDto> _dbEmployees = new();
    private HashSet<string> _departments = new();
    private HashSet<string> _positions = new();

    public EmployeesExcelParser(IERPDbContext context, ILogger<EmployeesExcelParser> logger) : base(logger)
    {
        _context = context;
    }

    private class EmployeeLookupDto
    {
        public string FirstNameAr { get; set; } = string.Empty;
        public string LastNameAr { get; set; } = string.Empty;
        public string FirstNameEn { get; set; } = string.Empty;
        public string LastNameEn { get; set; } = string.Empty;
        public string? DepartmentName { get; set; }
        public string? PositionName { get; set; }
        public DateTime HireDate { get; set; }
        public decimal BasicSalary { get; set; }
    }

    protected override async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        _dbEmployees = await _context.Employees
            .AsNoTracking()
            .Select(e => new
            {
                EmpNumber = e.EmployeeNumber.Trim().ToLower(),
                Lookup = new EmployeeLookupDto
                {
                    FirstNameAr = e.FirstNameAr,
                    LastNameAr = e.LastNameAr,
                    FirstNameEn = e.FirstNameEn,
                    LastNameEn = e.LastNameEn,
                    DepartmentName = e.Department != null ? e.Department.NameAr : null,
                    PositionName = e.Position != null ? e.Position.TitleAr : null,
                    HireDate = e.HireDate,
                    BasicSalary = e.BasicSalary
                }
            })
            .ToDictionaryAsync(x => x.EmpNumber, x => x.Lookup, cancellationToken);

        _departments = (await _context.Departments
            .AsNoTracking()
            .Select(d => d.NameAr.Trim().ToLower())
            .ToListAsync(cancellationToken))
            .ToHashSet();

        _positions = (await _context.Positions
            .AsNoTracking()
            .Select(p => p.TitleAr.Trim().ToLower())
            .ToListAsync(cancellationToken))
            .ToHashSet();
    }

    protected override ParsedEmployeeDto ParseRow(IXLRow row, int rowNumber)
    {
        var dto = new ParsedEmployeeDto();
        dto.EmployeeNumber = row.Cell(1).GetString().Trim();
        dto.FirstNameAr = row.Cell(2).GetString().Trim();
        dto.LastNameAr = row.Cell(3).GetString().Trim();
        dto.FirstNameEn = row.Cell(4).GetString().Trim();
        dto.LastNameEn = row.Cell(5).GetString().Trim();
        dto.DepartmentName = row.Cell(6).GetString().Trim();
        dto.PositionName = row.Cell(7).GetString().Trim();
        dto.HireDateStr = row.Cell(8).GetString().Trim();
        dto.BasicSalaryStr = row.Cell(9).GetString().Trim();

        return dto;
    }

    protected override void ValidateRow(ParsedEmployeeDto dto, HashSet<string> seenKeys)
    {
        if (string.IsNullOrEmpty(dto.EmployeeNumber))
        {
            dto.AddError("الرقم الوظيفي مطلوب.");
            return;
        }

        var normEmpNum = dto.EmployeeNumber.ToLower();

        if (_dbEmployees.TryGetValue(normEmpNum, out var existingEmp))
        {
            dto.IsUpdate = true;
            dto.AddWarning("الرقم الوظيفي موجود مسبقاً، سيتم تحديث بيانات الموظف الحالي.");
            dto.ExistingFirstNameAr = existingEmp.FirstNameAr;
            dto.ExistingLastNameAr = existingEmp.LastNameAr;
            dto.ExistingFirstNameEn = existingEmp.FirstNameEn;
            dto.ExistingLastNameEn = existingEmp.LastNameEn;
            dto.ExistingDepartmentName = existingEmp.DepartmentName;
            dto.ExistingPositionName = existingEmp.PositionName;
            dto.ExistingHireDateStr = existingEmp.HireDate.ToString("yyyy-MM-dd");
            dto.ExistingBasicSalaryStr = existingEmp.BasicSalary.ToString("N2");
        }

        if (string.IsNullOrEmpty(dto.FirstNameAr))
        {
            dto.AddError("الاسم الأول (عربي) مطلوب.");
        }

        if (string.IsNullOrEmpty(dto.LastNameAr))
        {
            dto.AddError("اسم العائلة (عربي) مطلوب.");
        }

        if (!string.IsNullOrEmpty(dto.DepartmentName) && !_departments.Contains(dto.DepartmentName.ToLower()))
        {
            dto.AddWarning($"القسم '{dto.DepartmentName}' غير موجود وسيتم تركه فارغاً.");
        }

        if (!string.IsNullOrEmpty(dto.PositionName) && !_positions.Contains(dto.PositionName.ToLower()))
        {
            dto.AddWarning($"المسمى الوظيفي '{dto.PositionName}' غير موجود وسيتم تركه فارغاً.");
        }

        if (!string.IsNullOrEmpty(dto.HireDateStr))
        {
            if (!DateTime.TryParse(dto.HireDateStr, out _))
            {
                dto.AddWarning($"صيغة تاريخ التعيين '{dto.HireDateStr}' غير صالحة. سيتم تعيين تاريخ اليوم.");
            }
        }

        if (!string.IsNullOrEmpty(dto.BasicSalaryStr))
        {
            if (!decimal.TryParse(dto.BasicSalaryStr, out _))
            {
                dto.AddWarning($"قيمة الراتب الأساسي '{dto.BasicSalaryStr}' غير صالحة. سيتم تعيين القيمة 0.");
            }
        }
    }

    protected override string? GetRowKey(ParsedEmployeeDto dto) => dto.EmployeeNumber;
}
