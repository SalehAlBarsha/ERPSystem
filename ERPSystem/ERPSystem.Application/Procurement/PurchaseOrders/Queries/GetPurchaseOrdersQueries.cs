using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Common.Models;
using ERPSystem.Application.Procurement.PurchaseOrders.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ClosedXML.Excel;
using System.IO;

namespace ERPSystem.Application.Procurement.PurchaseOrders.Queries;

public class GetPurchaseOrdersQuery : IRequest<List<PurchaseOrderDto>>
{
}

public class GetPurchaseOrdersQueryHandler : IRequestHandler<GetPurchaseOrdersQuery, List<PurchaseOrderDto>>
{
    private readonly IERPDbContext _context;
    public GetPurchaseOrdersQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PurchaseOrderDto>> Handle(GetPurchaseOrdersQuery request, CancellationToken cancellationToken)
    {
        return await _context.PurchaseOrders
            .AsNoTracking()
            .Include(p => p.Vendor)
            .OrderByDescending(p => p.OrderDate)
            .Select(p => new PurchaseOrderDto
            {
                Id = p.Id,
                OrderNumber = p.OrderNumber,
                OrderDate = p.OrderDate,
                ExpectedDeliveryDate = p.ExpectedDeliveryDate,
                VendorId = p.VendorId,
                VendorName = p.Vendor.NameAr,
                PurchaseRequestId = p.PurchaseRequestId,
                SupplierQuotationId = p.SupplierQuotationId,
                TotalAmount = p.TotalAmount,
                TaxAmount = p.TaxAmount,
                Status = p.Status,
                PaymentTerms = p.PaymentTerms,
                Notes = p.Notes,
                CreatedBy = p.CreatedBy
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetPurchaseOrderByIdQuery : IRequest<PurchaseOrderDto>
{
    public int Id { get; set; }
}

public class GetPurchaseOrderByIdQueryHandler : IRequestHandler<GetPurchaseOrderByIdQuery, PurchaseOrderDto>
{
    private readonly IERPDbContext _context;
    public GetPurchaseOrderByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PurchaseOrderDto> Handle(GetPurchaseOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var po = await _context.PurchaseOrders
            .AsNoTracking()
            .Include(p => p.Vendor)
            .Include(p => p.Lines)
                .ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("أمر الشراء غير موجود.");

        return new PurchaseOrderDto
        {
            Id = po.Id,
            OrderNumber = po.OrderNumber,
            OrderDate = po.OrderDate,
            ExpectedDeliveryDate = po.ExpectedDeliveryDate,
            VendorId = po.VendorId,
            VendorName = po.Vendor.NameAr,
            PurchaseRequestId = po.PurchaseRequestId,
            SupplierQuotationId = po.SupplierQuotationId,
            TotalAmount = po.TotalAmount,
            TaxAmount = po.TaxAmount,
            Status = po.Status,
            PaymentTerms = po.PaymentTerms,
            Notes = po.Notes,
            CreatedBy = po.CreatedBy,
            Lines = po.Lines.Select(l => new PurchaseOrderLineDto
            {
                Id = l.Id,
                ItemId = l.ItemId,
                ItemCode = l.Item.ItemCode,
                ItemName = l.Item.NameAr,
                Quantity = l.Quantity,
                ReceivedQuantity = l.ReceivedQuantity,
                UnitPrice = l.UnitPrice
            }).ToList()
        };
    }
}

public class ExportPurchaseOrderExcelQuery : IRequest<byte[]>
{
    public int Id { get; set; }
}

public class ExportPurchaseOrderExcelQueryHandler : IRequestHandler<ExportPurchaseOrderExcelQuery, byte[]>
{
    private readonly IERPDbContext _context;
    public ExportPurchaseOrderExcelQueryHandler(IERPDbContext context) => _context = context;

    public async Task<byte[]> Handle(ExportPurchaseOrderExcelQuery request, CancellationToken cancellationToken)
    {
        var po = await _context.PurchaseOrders
            .AsNoTracking()
            .Include(p => p.Vendor)
            .Include(p => p.Lines)
                .ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("أمر الشراء غير موجود.");

        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("أمر الشراء");

        // Header
        worksheet.Cell(1, 1).Value = "أمر شراء رقم:";
        worksheet.Cell(1, 2).Value = po.Id;
        worksheet.Cell(2, 1).Value = "رمز الأمر:";
        worksheet.Cell(2, 2).Value = po.OrderNumber;
        worksheet.Cell(3, 1).Value = "المورد:";
        worksheet.Cell(3, 2).Value = po.Vendor.NameAr;
        worksheet.Cell(4, 1).Value = "التاريخ:";
        worksheet.Cell(4, 2).Value = po.OrderDate.ToString("yyyy-MM-dd");
        worksheet.Cell(5, 1).Value = "تاريخ التوريد المتوقع:";
        worksheet.Cell(5, 2).Value = po.ExpectedDeliveryDate.ToString("yyyy-MM-dd");

        // Styles for header labels
        for (int r = 1; r <= 5; r++)
        {
            worksheet.Cell(r, 1).Style.Font.Bold = true;
            worksheet.Cell(r, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        // Table Header
        int tableStartRow = 7;
        worksheet.Cell(tableStartRow, 1).Value = "كود الصنف";
        worksheet.Cell(tableStartRow, 2).Value = "اسم الصنف";
        worksheet.Cell(tableStartRow, 3).Value = "الكمية المطلوبة";
        worksheet.Cell(tableStartRow, 4).Value = "سعر الوحدة";
        worksheet.Cell(tableStartRow, 5).Value = "الإجمالي";

        var tableHeaderRow = worksheet.Row(tableStartRow);
        tableHeaderRow.Style.Font.Bold = true;
        tableHeaderRow.Style.Fill.BackgroundColor = XLColor.CornflowerBlue;

        // Table Data
        int currentRow = tableStartRow + 1;
        foreach (var line in po.Lines)
        {
            worksheet.Cell(currentRow, 1).Value = line.Item.ItemCode;
            worksheet.Cell(currentRow, 2).Value = line.Item.NameAr;
            worksheet.Cell(currentRow, 3).Value = line.Quantity;
            worksheet.Cell(currentRow, 4).Value = line.UnitPrice;
            worksheet.Cell(currentRow, 5).Value = line.Quantity * line.UnitPrice;
            currentRow++;
        }

        // Total
        worksheet.Cell(currentRow, 4).Value = "الإجمالي:";
        worksheet.Cell(currentRow, 4).Style.Font.Bold = true;
        worksheet.Cell(currentRow, 5).Value = po.TotalAmount;
        worksheet.Cell(currentRow, 5).Style.Font.Bold = true;
        currentRow++;

        worksheet.Cell(currentRow, 4).Value = "قيمة الضريبة:";
        worksheet.Cell(currentRow, 4).Style.Font.Bold = true;
        worksheet.Cell(currentRow, 5).Value = po.TaxAmount;
        worksheet.Cell(currentRow, 5).Style.Font.Bold = true;
        currentRow++;

        worksheet.Cell(currentRow, 4).Value = "الصافي:";
        worksheet.Cell(currentRow, 4).Style.Font.Bold = true;
        worksheet.Cell(currentRow, 4).Style.Fill.BackgroundColor = XLColor.LightGreen;
        worksheet.Cell(currentRow, 5).Value = po.TotalAmount + po.TaxAmount;
        worksheet.Cell(currentRow, 5).Style.Font.Bold = true;
        worksheet.Cell(currentRow, 5).Style.Fill.BackgroundColor = XLColor.LightGreen;

        worksheet.Columns().AdjustToContents();
        worksheet.RightToLeft = true;

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}

public class GetPurchaseOrdersPagedQuery : IRequest<PagedResult<PurchaseOrderDto>>
{
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 0;
    public int PageSize { get; set; } = 10;
    public string? SortLabel { get; set; }
    public string? SortDirection { get; set; }
}

public class GetPurchaseOrdersPagedQueryHandler : IRequestHandler<GetPurchaseOrdersPagedQuery, PagedResult<PurchaseOrderDto>>
{
    private readonly IERPDbContext _context;
    public GetPurchaseOrdersPagedQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PagedResult<PurchaseOrderDto>> Handle(GetPurchaseOrdersPagedQuery request, CancellationToken cancellationToken)
    {
        var query = _context.PurchaseOrders
            .Include(p => p.Vendor)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            query = query.Where(p => p.OrderNumber.Contains(request.Search) ||
                                     (p.Vendor.NameAr != null && p.Vendor.NameAr.Contains(request.Search)) ||
                                     (p.Notes != null && p.Notes.Contains(request.Search)));
        }

        var totalItems = await query.CountAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.SortLabel))
        {
            query = request.SortLabel switch
            {
                "OrderNumber" => request.SortDirection == "Descending" ? query.OrderByDescending(p => p.OrderNumber) : query.OrderBy(p => p.OrderNumber),
                "OrderDate" => request.SortDirection == "Descending" ? query.OrderByDescending(p => p.OrderDate) : query.OrderBy(p => p.OrderDate),
                "VendorName" => request.SortDirection == "Descending" ? query.OrderByDescending(p => p.Vendor.NameAr) : query.OrderBy(p => p.Vendor.NameAr),
                "TotalAmount" => request.SortDirection == "Descending" ? query.OrderByDescending(p => p.TotalAmount) : query.OrderBy(p => p.TotalAmount),
                _ => request.SortDirection == "Descending" ? query.OrderByDescending(p => p.OrderDate) : query.OrderBy(p => p.OrderDate)
            };
        }
        else
        {
            query = query.OrderByDescending(p => p.OrderDate).ThenByDescending(p => p.Id);
        }

        var itemsQuery = query;
        if (request.PageSize > 0)
        {
            itemsQuery = itemsQuery.Skip(request.PageNumber * request.PageSize).Take(request.PageSize);
        }

        var mapped = await itemsQuery.Select(p => new PurchaseOrderDto
        {
            Id = p.Id,
            OrderNumber = p.OrderNumber,
            OrderDate = p.OrderDate,
            ExpectedDeliveryDate = p.ExpectedDeliveryDate,
            VendorId = p.VendorId,
            VendorName = p.Vendor.NameAr,
            PurchaseRequestId = p.PurchaseRequestId,
            SupplierQuotationId = p.SupplierQuotationId,
            TotalAmount = p.TotalAmount,
            TaxAmount = p.TaxAmount,
            Status = p.Status,
            PaymentTerms = p.PaymentTerms,
            Notes = p.Notes,
            CreatedBy = p.CreatedBy
        }).ToListAsync(cancellationToken);

        return new PagedResult<PurchaseOrderDto>(mapped, totalItems, request.PageNumber, request.PageSize);
    }
}


