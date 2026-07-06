using Microsoft.EntityFrameworkCore;
using OrderManagement.Entities.Models;

namespace OrderManagement.Context
{
    public class OrderDbContext:DbContext
    {
        public OrderDbContext(DbContextOptions<OrderDbContext> options) : base(options)
        {
        }
        public DbSet<InventoryItem> InventoryItems { get; set; } = null!;
        public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;
        public DbSet<OutboxState> OutboxStates { get; set; } = null!;
        public DbSet<InboxState> InboxStates { get; set; } = null!;
    }
}
