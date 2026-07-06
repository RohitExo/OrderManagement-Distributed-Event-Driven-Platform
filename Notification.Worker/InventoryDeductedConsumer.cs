using MassTransit;
using Microsoft.Extensions.Logging;
using Notification.Worker.Consumer;
using OrderManagement.Contracts.Events;

namespace Notification.Worker
{
    public class InventoryDeductedConsumer : IConsumer<InventoryDeducted>
    {
        private readonly IMailService _mailService;
        private readonly ILogger<InventoryDeductedConsumer> _logger;

        public InventoryDeductedConsumer(IMailService mailService, ILogger<InventoryDeductedConsumer> logger)
        {
            _mailService = mailService;
            _logger      = logger;
        }

        public async Task Consume(ConsumeContext<InventoryDeducted> context)
        {
            var msg = context.Message;
            try
            {
                await _mailService.SendOrderConfirmedAsync(
                    msg.CustomerEmail,
                    $"Item #{msg.InventoryItemId}",
                    msg.Quantity);

                _logger.LogInformation(
                    "Order-confirmed email sent. OrderId={OrderId} Email={Email}",
                    msg.OrderId, msg.CustomerEmail);
            }
            catch (Exception ex)
            {
                // Log and ack — do NOT rethrow; a broken SMTP config must never
                // dead-letter a valid inventory-deducted message.
                _logger.LogError(ex,
                    "Failed to send order-confirmed email. OrderId={OrderId} Email={Email}",
                    msg.OrderId, msg.CustomerEmail);
            }
        }
    }
}
