namespace Notification.Worker.Consumer
{
    public interface IMailService
    {
        Task SendOrderConfirmedAsync(string recipientEmail, string itemName, int quantity);
        Task SendOrderFailedAsync(string recipientEmail, string itemName, int quantity, string reason);
    }
}
