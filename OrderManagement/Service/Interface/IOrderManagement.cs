using OrderManagement.Entities.DTOs;

namespace OrderManagement.Service.Interface
{
    public interface IOrderManagement
    {
        Task<List<InventoryItemDto>> GetInventoryList();
        Task OrderPlaced(OrderPayload orderPayload);
    }
}
