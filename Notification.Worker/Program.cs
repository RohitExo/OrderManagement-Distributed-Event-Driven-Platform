using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Notification.Worker;
using Notification.Worker.Consumer;
using OrderManagement.Contracts.Events;

var builder = Host.CreateApplicationBuilder(args);

// --- Mail ---
builder.Services
    .AddFluentEmail(builder.Configuration["Mail:FromEmail"])
    .AddSmtpSender(
        builder.Configuration["Mail:SmtpHost"],
        builder.Configuration.GetValue<int>("Mail:SmtpPort"),
        builder.Configuration["Mail:SmtpUser"],
        builder.Configuration["Mail:SmtpPassword"]);

builder.Services.AddTransient<IMailService, MailService>();

// --- Service Bus Topology ---
// Topic names must match what Inventory.Worker publishes to.
var inventoryDeductedTopic = builder.Configuration["ServiceBus:Topics:InventoryDeducted"]        ?? "inventory-deducted";
var inventoryFailedTopic   = builder.Configuration["ServiceBus:Topics:InventoryDeductionFailed"] ?? "inventory-deduction-failed";
var subscription           = builder.Configuration["ServiceBus:Subscriptions:NotificationWorker"] ?? "notification-worker";

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<InventoryDeductedConsumer>();
    x.AddConsumer<InventoryDeductionFailedConsumer>();

    x.UsingAzureServiceBus((context, cfg) =>
    {
        cfg.Host(builder.Configuration.GetConnectionString("ServiceBus"));

        // Register topic names
        cfg.Message<InventoryDeducted>(m         => m.SetEntityName(inventoryDeductedTopic));
        cfg.Message<InventoryDeductionFailed>(m  => m.SetEntityName(inventoryFailedTopic));

        // Subscribe to inventory-deducted topic
        cfg.SubscriptionEndpoint<InventoryDeducted>(subscription, e =>
        {
            e.ConfigureConsumer<InventoryDeductedConsumer>(context);
            e.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(10)));
        });

        // Subscribe to inventory-deduction-failed topic
        cfg.SubscriptionEndpoint<InventoryDeductionFailed>(subscription, e =>
        {
            e.ConfigureConsumer<InventoryDeductionFailedConsumer>(context);
            e.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(10)));
        });
    });
});

var host = builder.Build();
host.Run();
