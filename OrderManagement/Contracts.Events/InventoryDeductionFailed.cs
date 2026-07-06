namespace OrderManagement.Contracts.Events
{
    public record InventoryDeductionFailed(
        Guid OrderId,
        int InventoryItemId,
        int Quantity,
        string CustomerEmail,
        string Reason,
        DateTime CreatedAtUtc);
}
