using MediatR;

namespace ERPSystem.Application.HR.Employees.Queries
{
    public class ExportEmployeesQuery : IRequest<byte[]>
    {
        public string? SearchString { get; set; }
        public string? SortLabel { get; set; }
        public string? SortDirection { get; set; }
        public int? DepartmentId { get; set; }
        public bool? IsActive { get; set; }
        public int? PositionId { get; set; }
    }
}
