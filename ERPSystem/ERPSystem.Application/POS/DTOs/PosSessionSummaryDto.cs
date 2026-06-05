using System;
using System.Collections.Generic;

namespace ERPSystem.Application.POS.DTOs;

public class PosSessionSummaryDto
{
    public int SessionId { get; set; }
    public string SessionNumber { get; set; } = string.Empty;
    public string PosConfigName { get; set; } = string.Empty;

    public string OpenedByUserName { get; set; } = string.Empty;
    public string? ClosedByUserName { get; set; }
    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    public decimal OpeningBalance { get; set; }
    public decimal? ClosingBalance { get; set; }
    public decimal ExpectedBalance { get; set; }
    public decimal Difference { get; set; }
    public string? DifferenceNotes { get; set; }

    // إحصائيات المبيعات
    public int TotalOrdersCount { get; set; }
    public decimal TotalSalesAmount { get; set; }
    public decimal CashSalesAmount { get; set; }
    public decimal CardSalesAmount { get; set; }
    public decimal CreditSalesAmount { get; set; }

    // إحصائيات المرتجعات
    public int TotalRefundsCount { get; set; }
    public decimal TotalRefundsAmount { get; set; }
    public decimal CashRefundsAmount { get; set; }

    // إحصائيات الخزينة
    public decimal TotalCashInAmount { get; set; }
    public decimal TotalCashOutAmount { get; set; }
    public decimal TotalCashDropAmount { get; set; }
    public decimal TotalDebtCollectionAmount { get; set; }

    // النقد المتوقع في الدرج
    public decimal ExpectedCashInDrawer => OpeningBalance + CashSalesAmount - CashRefundsAmount + TotalCashInAmount - TotalCashOutAmount - TotalCashDropAmount + TotalDebtCollectionAmount;

    // المبيعات مقسمة حسب طريقة الدفع التفصيلية
    public List<PaymentMethodSummaryDto> PaymentMethodsBreakdown { get; set; } = new();
}

public class PaymentMethodSummaryDto
{
    public string PaymentMethodName { get; set; } = string.Empty;
    public string PaymentMethodCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public int TransactionCount { get; set; }
}
