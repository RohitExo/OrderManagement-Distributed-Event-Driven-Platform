using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OrderManagement.Entities.DTOs;
using OrderManagement.Service.Interface;

namespace OrderManagement.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class OrderManagementController : ControllerBase
    {
        private readonly IOrderManagement orderManagement;

        public OrderManagementController(IOrderManagement orderManagement)
        {
            this.orderManagement = orderManagement;
        }

        /// <summary>Gets all inventory items.</summary>
        [HttpGet("inventory")]
        public async Task<ActionResult<List<InventoryItemDto>>> GetInventoryList()
        {
            var result = await this.orderManagement.GetInventoryList();
            
            return Ok(result);
        }

        /// <summary>Places a new order.</summary>
        [HttpPost("order")]
        public async Task<IActionResult> PlaceOrder([FromBody] OrderPayload orderPayload)
        {
            await this.orderManagement.OrderPlaced(orderPayload);
            return Accepted();
        }
    }
}
