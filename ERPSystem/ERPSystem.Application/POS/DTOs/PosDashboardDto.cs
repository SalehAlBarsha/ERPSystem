using System.Collections.Generic;

namespace ERPSystem.Application.POS.DTOs;

public class PosDashboardDto
{
    public decimal TotalSalesToday { get; set; }
    public int TotalOrdersTodayCount { get; set; }
    public int ActiveSessionsCount { get; set; }
    public decimal CashInDrawersTotal { get; set; }

    public List<PosSessionDto> ActiveSessions { get; set; } = new();
    public List<PosOrderDto> RecentOrders { get; set; } = new();
    public List<SalesByTerminalDto> SalesByTerminal { get; set; } = new();
    public List<SalesByPaymentMethodDto> SalesByPaymentMethod { get; set; } = new();
    public List<SalesByProductDto> TopSellingProducts { get; set; } = new();
}

public class SalesByTerminalDto
{
    public string TerminalName { get; set; } = string.Empty;
    public string TerminalCode { get; set; } = string.Empty;
    public decimal TotalSales { get; set; }
    public int OrdersCount { get; set; }
}

public class SalesByPaymentMethodDto
{
    public string PaymentMethodName { get; set; } = string.Empty;
    public string PaymentMethodCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
}

public class SalesByProductDto
{
    public string ProductName { get; set; } = string.Empty;
    public string ProductCode { get; set; } = string.Empty;
    public decimal TotalQuantity { get; set; }
    public decimal TotalSales { get; set; }
}

