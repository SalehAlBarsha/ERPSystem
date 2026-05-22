using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Common.Models;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace ERPSystem.Application.HR.Employees.Queries
{
    public class GetEmployeesPagedQueryHandler : IRequestHandler<GetEmployeesPagedQuery, PagedResult<Employee>>
    {
        private readonly IERPDbContext _context;

        public GetEmployeesPagedQueryHandler(IERPDbContext context)
        {
            _context = context;
        }

        public async Task<PagedResult<Employee>> Handle(GetEmployeesPagedQuery request, CancellationToken cancellationToken)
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

            var totalItems = await query.CountAsync(cancellationToken);

            var items = await query
                .Skip(request.PageNumber * request.PageSize) // MudBlazor TableState.Page starts from 0
                .Take(request.PageSize)
                .ToListAsync(cancellationToken);

            return new PagedResult<Employee>(items, totalItems, request.PageNumber, request.PageSize);
        }
    }
}
