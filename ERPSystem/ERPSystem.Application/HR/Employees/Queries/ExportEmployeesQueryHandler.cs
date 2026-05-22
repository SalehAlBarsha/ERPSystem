using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.IO;
using System.Linq;

namespace ERPSystem.Application.HR.Employees.Queries
{
    public class ExportEmployeesQueryHandler : IRequestHandler<ExportEmployeesQuery, byte[]>
    {
        private readonly IERPDbContext _context;

        public ExportEmployeesQueryHandler(IERPDbContext context)
        {
            _context = context;
        }

        public async Task<byte[]> Handle(ExportEmployeesQuery request, CancellationToken cancellationToken)
        {
            var query = _context.Employees
                .Include(e => e.Department)
                .Include(e => e.Position)
                .Include(e => e.CostCenter)
                .Include(e => e.User)
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchString))
            {
                var search = request.SearchString.ToLower();
                query = query.Where(e => 
                    e.FirstNameAr.ToLower().Contains(search) || 
                    e.LastNameAr.ToLower().Contains(search) ||
                    e.EmployeeNumber.ToLower().Contains(search) ||
                    (e.FirstNameEn != null && e.FirstNameEn.ToLower().Contains(search)) ||
                    (e.LastNameEn != null && e.LastNameEn.ToLower().Contains(search)));
            }

            if (request.DepartmentId.HasValue && request.DepartmentId > 0)
            {
                query = query.Where(e => e.DepartmentId == request.DepartmentId.Value);
            }

            if (request.PositionId.HasValue && request.PositionId > 0)
            {
                query = query.Where(e => e.PositionId == request.PositionId.Value);
            }

            if (request.IsActive.HasValue)
            {
                query = query.Where(e => e.IsActive == request.IsActive.Value);
            }

            // Sorting
            query = request.SortLabel switch
            {
                "Name" => request.SortDirection == "Descending" ? query.OrderByDescending(e => e.FirstNameAr) : query.OrderBy(e => e.FirstNameAr),
                "Number" => request.SortDirection == "Descending" ? query.OrderByDescending(e => e.EmployeeNumber) : query.OrderBy(e => e.EmployeeNumber),
                "Department" => request.SortDirection == "Descending" ? query.OrderByDescending(e => e.Department!.NameAr) : query.OrderBy(e => e.Department!.NameAr),
                "Position" => request.SortDirection == "Descending" ? query.OrderByDescending(e => e.Position!.TitleAr) : query.OrderBy(e => e.Position!.TitleAr),
                "Status" => request.SortDirection == "Descending" ? query.OrderByDescending(e => e.IsActive) : query.OrderBy(e => e.IsActive),
                _ => request.SortDirection == "Descending" ? query.OrderByDescending(e => e.Id) : query.OrderBy(e => e.Id),
            };

            var employees = await query.ToListAsync(cancellationToken);

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("الموظفين");

            // Add Header
            worksheet.Cell(1, 1).Value = "الرقم الوظيفي";
            worksheet.Cell(1, 2).Value = "الاسم (عربي)";
            worksheet.Cell(1, 3).Value = "الاسم (إنجليزي)";
            worksheet.Cell(1, 4).Value = "الإدارة/القسم";
            worksheet.Cell(1, 5).Value = "المسمى الوظيفي";
            worksheet.Cell(1, 6).Value = "الحالة";
            worksheet.Cell(1, 7).Value = "تاريخ التعيين";
            worksheet.Cell(1, 8).Value = "الراتب الأساسي";

            // Format Header
            var headerRow = worksheet.Row(1);
            headerRow.Style.Font.Bold = true;
            headerRow.Style.Fill.BackgroundColor = XLColor.LightGray;

            // Add Data
            for (int i = 0; i < employees.Count; i++)
            {
                var emp = employees[i];
                int row = i + 2;
                
                worksheet.Cell(row, 1).Value = emp.EmployeeNumber;
                worksheet.Cell(row, 2).Value = $"{emp.FirstNameAr} {emp.LastNameAr}";
                worksheet.Cell(row, 3).Value = $"{emp.FirstNameEn} {emp.LastNameEn}";
                worksheet.Cell(row, 4).Value = emp.Department?.NameAr ?? "-";
                worksheet.Cell(row, 5).Value = emp.Position?.TitleAr ?? "-";
                worksheet.Cell(row, 6).Value = emp.IsActive ? "نشط" : "موقف";
                worksheet.Cell(row, 7).Value = emp.HireDate.ToString("yyyy-MM-dd");
                worksheet.Cell(row, 8).Value = emp.BasicSalary;
            }

            worksheet.Columns().AdjustToContents();
            worksheet.RightToLeft = true; // For Arabic layout

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }
    }
}
