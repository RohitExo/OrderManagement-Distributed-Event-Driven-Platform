using System.ComponentModel.DataAnnotations;

namespace OrderManagement.Entities.DTOs
{
    public class OrderPayload
    {
        [Required]
        public int InventoryItemId { get; set; }

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be greater than 0.")]
        public int Quantity { get; set; }

        [Required]
        [EmailAddress(ErrorMessage = "A valid customer email is required.")]
        public string CustomerEmail { get; set; } = string.Empty;
    }
}
