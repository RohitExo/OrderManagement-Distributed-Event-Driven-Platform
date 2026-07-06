using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderManagement.Context;
using OrderManagement.Contracts.Events;
using OrderManagement.Entities.Models;

namespace Inventory.Worker
{
    public class OrderPlacedConsumer : IConsumer<OrderPlaced>
    {
        private readonly OrderDbContext dbContext;

        public OrderPlacedConsumer(OrderDbContext dbContext)
        {
            this.dbContext = dbContext;
        }

        public async Task Consume(ConsumeContext<OrderPlaced> context)
        {
            var message = context.Message;

            // Idempotency: skip if already processed
            var alreadyProcessed = await dbContext.InboxStates
                .AnyAsync(x => x.MessageId == message.OrderId
                            && x.ConsumerId == nameof(OrderPlacedConsumer));

            if (alreadyProcessed)
                return;

            var inboxState = new InboxState
            {
                MessageId = message.OrderId,
                ConsumerId = nameof(OrderPlacedConsumer),
                Status = "Processing",
                CreatedAtUtc = DateTime.UtcNow
            };

            dbContext.InboxStates.Add(inboxState);

            var item = await dbContext.InventoryItems
                .FirstOrDefaultAsync(x => x.InventoryItemId == message.InventoryItemId && x.IsActive);

            if (item is null || item.QuantityOnHand < message.Quantity)
            {
                var reason = item is null
                    ? $"Inventory item {message.InventoryItemId} not found or inactive."
                    : $"Insufficient stock for item {item.ItemName}. Requested: {message.Quantity}, Available: {item.QuantityOnHand}.";

                inboxState.Status = "Failed";
                inboxState.ErrorMessage = reason;
                inboxState.ConsumedAtUtc = DateTime.UtcNow;

                await dbContext.SaveChangesAsync();

                await context.Publish(new InventoryDeductionFailed(
                    message.OrderId,
                    message.InventoryItemId,
                    message.Quantity,
                    message.CustomerEmail,
                    reason,
                    DateTime.UtcNow));

                return;
            }

            item.QuantityOnHand -= message.Quantity;
            item.UpdatedAtUtc = DateTime.UtcNow;

            inboxState.Status = "Completed";
            inboxState.ConsumedAtUtc = DateTime.UtcNow;

            await dbContext.SaveChangesAsync();

            await context.Publish(new InventoryDeducted(
                message.OrderId,
                message.InventoryItemId,
                message.Quantity,
                message.CustomerEmail,
                DateTime.UtcNow));
        }
    }
}
