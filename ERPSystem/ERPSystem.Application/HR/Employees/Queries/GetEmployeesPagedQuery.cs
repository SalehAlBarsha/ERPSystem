using ERPSystem.Application.Common.Models;
using ERPSystem.Domain.HR.Entities;
using MediatR;

namespace ERPSystem.Application.HR.Employees.Queries
{
    public class GetEmployeesPagedQuery : IRequest<PagedResult<Employee>>
    {
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public string? SearchString { get; set; }
        public string? SortLabel { get; set; }
        public string? SortDirection { get; set; }
        public int? DepartmentId { get; set; }
        public bool? IsActive { get; set; }
        public int? PositionId { get; set; }
    }
}
