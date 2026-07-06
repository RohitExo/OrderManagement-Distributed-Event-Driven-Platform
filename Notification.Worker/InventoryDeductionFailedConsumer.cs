using MassTransit;
using Microsoft.Extensions.Logging;
using Notification.Worker.Consumer;
using OrderManagement.Contracts.Events;

namespace Notification.Worker
{
    public class InventoryDeductionFailedConsumer : IConsumer<InventoryDeductionFailed>
    {
        private readonly IMailService _mailService;
        private readonly ILogger<InventoryDeductionFailedConsumer> _logger;

        public InventoryDeductionFailedConsumer(IMailService mailService, ILogger<InventoryDeductionFailedConsumer> logger)
        {
            _mailService = mailService;
            _logger      = logger;
        }

        public async Task Consume(ConsumeContext<InventoryDeductionFailed> context)
        {
            var msg = context.Message;
            try
            {
                await _mailService.SendOrderFailedAsync(
                    msg.CustomerEmail,
                    $"Item #{msg.InventoryItemId}",
                    msg.Quantity,
                    msg.Reason);

                _logger.LogInformation(
                    "Order-failed email sent. OrderId={OrderId} Email={Email}",
                    msg.OrderId, msg.CustomerEmail);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to send order-failed email. OrderId={OrderId} Email={Email}",
                    msg.OrderId, msg.CustomerEmail);
            }
        }
    }
}
