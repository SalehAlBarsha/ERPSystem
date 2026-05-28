namespace ERPSystem.Domain.Procurement.Enums;

public enum PurchaseOrderStatus
{
    Draft = 1,
    Approved = 2,
    SentToVendor = 3,
    PartiallyReceived = 4,
    FullyReceived = 5,
    Closed = 6,
    Canceled = 7
}
