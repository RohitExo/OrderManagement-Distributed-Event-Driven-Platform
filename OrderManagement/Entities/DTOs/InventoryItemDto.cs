using System.ComponentModel.DataAnnotations;

namespace OrderManagement.Entities.DTOs
{
    public class InventoryItemDto
    {
        public int InventoryItemId { get; set; }

        [Required(ErrorMessage = "SKU is required.")]
        [StringLength(50, ErrorMessage = "SKU cannot exceed 50 characters.")]
        public string Sku { get; set; } = string.Empty;

        [Required(ErrorMessage = "Item name is required.")]
        [StringLength(200, ErrorMessage = "Item name cannot exceed 200 characters.")]
        public string ItemName { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "Description cannot exceed 500 characters.")]
        public string? Description { get; set; }

        [StringLength(100, ErrorMessage = "Category cannot exceed 100 characters.")]
        public string? Category { get; set; }

        [Required]
        [Range(0.01, double.MaxValue, ErrorMessage = "Unit price must be greater than 0.")]
        public decimal UnitPrice { get; set; }

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Quantity on hand cannot be negative.")]
        public int QuantityOnHand { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "Reorder level cannot be negative.")]
        public int ReorderLevel { get; set; } = 10;

        public bool IsActive { get; set; } = true;
    }
}
