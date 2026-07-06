using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderManagement.Context;
using OrderManagement.Contracts.Events;
using OrderManagement.Entities.DTOs;
using OrderManagement.Entities.Models;
using OrderManagement.Service.Interface;
using System.Text.Json;

namespace OrderManagement.Service
{
    public class OrderManagementService : IOrderManagement
    {
        private readonly OrderDbContext orderDbContext;
        private readonly IBus bus;

        public OrderManagementService(OrderDbContext orderDbContext, IBus bus)
        {
            this.orderDbContext = orderDbContext;
            this.bus = bus;
        }

        public async Task<List<InventoryItemDto>> GetInventoryList()
        {
            return await orderDbContext.InventoryItems
                .Where(x => x.IsActive)
                .Select(x => new InventoryItemDto
                {
                    InventoryItemId = x.InventoryItemId,
                    Sku             = x.Sku,
                    ItemName        = x.ItemName,
                    Description     = x.Description,
                    Category        = x.Category,
                    UnitPrice       = x.UnitPrice,
                    QuantityOnHand  = x.QuantityOnHand,
                    ReorderLevel    = x.ReorderLevel,
                    IsActive        = x.IsActive
                })
                .OrderBy(x => x.ItemName)
                .ToListAsync();
        }

        public async Task OrderPlaced(OrderPayload orderPayload)
        {
            // Validate
            var inventoryItem = await orderDbContext.InventoryItems
                .FirstOrDefaultAsync(x => x.InventoryItemId == orderPayload.InventoryItemId && x.IsActive);

            if (inventoryItem is null)
                throw new KeyNotFoundException($"Inventory item {orderPayload.InventoryItemId} not found.");

            if (inventoryItem.QuantityOnHand < orderPayload.Quantity)
                throw new InvalidOperationException(
                    $"Insufficient stock for '{inventoryItem.ItemName}'. " +
                    $"Requested: {orderPayload.Quantity}, Available: {inventoryItem.QuantityOnHand}.");

            var orderId = Guid.NewGuid();

            var orderPlaced = new OrderPlaced(
                orderId,
                orderPayload.InventoryItemId,
                orderPayload.Quantity,
                orderPayload.CustomerEmail,   // was missing — caused ctor mismatch
                DateTime.UtcNow);

            // 1. Persist outbox row (durable record in case publish fails)
            var outboxMessage = new OutboxMessage
            {
                MessageId    = orderId,
                MessageType  = nameof(OrderPlaced),
                Body         = JsonSerializer.Serialize(orderPlaced),
                Status       = "Pending",
                CreatedAtUtc = DateTime.UtcNow
            };
            orderDbContext.OutboxMessages.Add(outboxMessage);
            await orderDbContext.SaveChangesAsync();

            // 2. Publish to Azure Service Bus — simple direct call
            await bus.Publish(orderPlaced);

            // 3. Mark outbox row processed
            outboxMessage.Status         = "Processed";
            outboxMessage.ProcessedAtUtc = DateTime.UtcNow;
            await orderDbContext.SaveChangesAsync();
        }
    }
}
