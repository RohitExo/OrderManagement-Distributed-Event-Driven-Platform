using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderManagement.Context;
using OrderManagement.Contracts.Events;
using OrderManagement.Service;
using OrderManagement.Service.Interface;

var builder = WebApplication.CreateBuilder(args);

// --- API ---
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
    options.SwaggerDoc("v1", new() { Title = "Order Management API", Version = "v1" }));

// --- Database ---
builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("OrderDb")));

// --- Application services ---
builder.Services.AddScoped<IOrderManagement, OrderManagementService>();

// --- Service Bus (publisher only — no consumers in this project) ---
var orderPlacedTopic = builder.Configuration["ServiceBus:Topics:OrderPlaced"] ?? "order-placed";

builder.Services.AddMassTransit(x =>
{
    x.UsingAzureServiceBus((context, cfg) =>
    {
        cfg.Host(builder.Configuration.GetConnectionString("ServiceBus"));

        // Bind the OrderPlaced type to its topic name so bus.Publish<OrderPlaced>() routes correctly
        cfg.Message<OrderPlaced>(m => m.SetEntityName(orderPlacedTopic));
    });
});

var app = builder.Build();

// --- Global error handler ---
app.UseExceptionHandler(errApp =>
    errApp.Run(async ctx =>
    {
        ctx.Response.ContentType = "application/json";
        var ex = ctx.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
        ctx.Response.StatusCode = ex switch
        {
            KeyNotFoundException      => 404,
            InvalidOperationException => 400,
            _                         => 500
        };
        await ctx.Response.WriteAsJsonAsync(new { error = ex?.Message ?? "Unexpected error." });
    }));

// --- Static UI (wwwroot/index.html served at /) ---
app.UseDefaultFiles();   // / ? /index.html
app.UseStaticFiles();    // serves wwwroot/

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Order Management API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
