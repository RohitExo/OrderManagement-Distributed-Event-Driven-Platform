namespace OrderManagement.Contracts.Events
{
    public record OrderPlaced(
        Guid OrderId,
        int InventoryItemId,
        int Quantity,
        string CustomerEmail,
        DateTime CreatedAtUtc);
}
