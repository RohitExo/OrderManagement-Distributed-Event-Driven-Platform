using FluentEmail.Core;

namespace Notification.Worker.Consumer
{
    public class MailService : IMailService
    {
        private readonly IFluentEmail _fluentEmail;

        public MailService(IFluentEmail fluentEmail)
        {
            _fluentEmail = fluentEmail;
        }

        public async Task SendOrderConfirmedAsync(string recipientEmail, string itemName, int quantity)
        {
            var email = await _fluentEmail
                .To(recipientEmail)
                .Subject("Order Confirmed - Inventory Updated")
                .Body($"Hello,\n\nYour order has been confirmed. {quantity} unit(s) of '{itemName}' have been reserved.\n\nThank you for your order.")
                .SendAsync();

            if (!email.Successful)
                throw new Exception($"Failed to send confirmation email: {string.Join(", ", email.ErrorMessages)}");
        }

        public async Task SendOrderFailedAsync(string recipientEmail, string itemName, int quantity, string reason)
        {
            var email = await _fluentEmail
                .To(recipientEmail)
                .Subject("Order Failed - Inventory Unavailable")
                .Body($"Hello,\n\nUnfortunately your order for {quantity} unit(s) of '{itemName}' could not be processed.\n\nReason: {reason}\n\nPlease contact support if you need assistance.")
                .SendAsync();

            if (!email.Successful)
                throw new Exception($"Failed to send failure email: {string.Join(", ", email.ErrorMessages)}");
        }
    }
}
