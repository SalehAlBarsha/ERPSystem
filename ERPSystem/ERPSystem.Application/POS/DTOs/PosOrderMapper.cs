using System;
using System.Collections.Generic;
using System.Linq;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Domain.POS.Entities;

namespace ERPSystem.Application.POS.DTOs;

public static class PosOrderMapper
{
    public static PosOrderDto MapToDto(PosOrder order)
    {
        return new PosOrderDto
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            SessionId = order.SessionId,
            SessionNumber = order.Session?.SessionNumber ?? string.Empty,
            CashierName = order.Session?.OpenedByUser?.FullNameAr ?? order.Session?.OpenedByUser?.Username ?? string.Empty,
            BranchName = order.Session?.PosConfig?.Branch?.NameAr ?? order.Session?.PosConfig?.DefaultWarehouse?.NameAr ?? string.Empty,
            WarehouseId = order.WarehouseId ?? order.Session?.PosConfig?.DefaultWarehouseId,
            WarehouseName = order.Warehouse?.NameAr ?? order.Session?.PosConfig?.DefaultWarehouse?.NameAr,
            CustomerId = order.CustomerId,
            CustomerName = order.Customer?.NameAr ?? order.Customer?.NameEn,
            CustomerPhone = order.Customer?.Phone,
            OrderDate = order.OrderDate,
            SubTotal = order.SubTotal,
            DiscountAmount = order.DiscountAmount,
            DiscountPercentage = order.DiscountPercentage,
            TaxableAmount = order.TaxableAmount,
            TaxAmount = order.TaxAmount,
            TotalAmount = order.TotalAmount,
            PaidAmount = order.PaidAmount,
            ChangeAmount = order.ChangeAmount,
            RemainingAmount = order.RemainingAmount,
            Status = order.Status,
            Type = order.Type,
            OriginalOrderId = order.OriginalOrderId,
            OriginalOrderNumber = order.OriginalOrder?.OrderNumber,
            LocalId = order.LocalId,
            IsSynced = order.IsSynced,
            SyncedAt = order.SyncedAt,
            Notes = order.Notes,
            Lines = order.Lines.Select(l => new PosOrderLineDto
            {
                Id = l.Id,
                OrderId = l.OrderId,
                ItemId = l.ItemId,
                ItemCode = l.Item?.ItemCode ?? string.Empty,
                ItemNameAr = l.ItemNameAr,
                ItemBarcode = l.ItemBarcode,
                Quantity = l.Quantity,
                UnitOfMeasureId = l.UnitOfMeasureId,
                UnitOfMeasureName = l.UnitOfMeasure?.NameAr ?? string.Empty,
                UnitPrice = l.UnitPrice,
                UnitCost = l.UnitCost,
                DiscountPercentage = l.DiscountPercentage,
                DiscountAmount = l.DiscountAmount,
                TaxAmount = l.TaxAmount,
                LineTotal = l.LineTotal,
                LineOrder = l.LineOrder,
                Notes = l.Notes,
                OriginalLineId = l.OriginalLineId,
                ReturnedQuantity = l.ReturnedQuantity
            }).ToList(),
            Payments = order.Payments.Select(p => new PosPaymentDto
            {
                Id = p.Id,
                OrderId = p.OrderId,
                OrderNumber = order.OrderNumber,
                PaymentMethodId = p.PaymentMethodId,
                PaymentMethodName = p.PaymentMethod?.NameAr ?? string.Empty,
                PaymentMethodCode = p.PaymentMethod?.Code ?? string.Empty,
                Amount = p.Amount,
                PaymentDate = p.PaymentDate,
                Reference = p.Reference,
                Type = p.Type,
                Notes = p.Notes,
                IsUnallocated = p.IsUnallocated,
                IsAllocated = p.IsAllocated
            }).ToList()
        };
    }
}
