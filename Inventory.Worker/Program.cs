using Inventory.Worker;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderManagement.Context;
using OrderManagement.Contracts.Events;

var builder = Host.CreateApplicationBuilder(args);

// --- Database ---
builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("OrderDb")));

// --- Service Bus Topology ---
// Reads topic/subscription names from appsettings.json ServiceBus section.
// Topic names must match what OrderManagement API publishes to.
var orderPlacedTopic       = builder.Configuration["ServiceBus:Topics:OrderPlaced"]              ?? "order-placed";
var inventoryDeductedTopic = builder.Configuration["ServiceBus:Topics:InventoryDeducted"]        ?? "inventory-deducted";
var inventoryFailedTopic   = builder.Configuration["ServiceBus:Topics:InventoryDeductionFailed"] ?? "inventory-deduction-failed";
var subscription           = builder.Configuration["ServiceBus:Subscriptions:InventoryWorker"]   ?? "inventory-worker";

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<OrderPlacedConsumer>();

    x.UsingAzureServiceBus((context, cfg) =>
    {
        cfg.Host(builder.Configuration.GetConnectionString("ServiceBus"));

        // Register outbound topic names so Publish<T>() routes correctly
        cfg.Message<OrderPlaced>(m           => m.SetEntityName(orderPlacedTopic));
        cfg.Message<InventoryDeducted>(m      => m.SetEntityName(inventoryDeductedTopic));
        cfg.Message<InventoryDeductionFailed>(m => m.SetEntityName(inventoryFailedTopic));

        // Subscribe to the order-placed topic with our subscription name
        cfg.SubscriptionEndpoint<OrderPlaced>(subscription, e =>
        {
            e.ConfigureConsumer<OrderPlacedConsumer>(context);

            // Retry 3 times with 10s intervals before moving to dead-letter
            e.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(10)));
        });
    });
});

var host = builder.Build();
host.Run();
