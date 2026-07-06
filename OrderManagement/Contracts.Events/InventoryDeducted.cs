namespace OrderManagement.Contracts.Events
{
    public record InventoryDeducted(
        Guid OrderId,
        int InventoryItemId,
        int Quantity,
        string CustomerEmail,
        DateTime CreatedAtUtc);
}
