using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrderManagement.Entities.Models
{
    [Table("OutboxState", Schema = "dbo")]
    public class OutboxState
    {
        [Key]
        public long OutboxStateId { get; set; }

        [Required]
        public Guid OutboxId { get; set; }

        [Required]
        [MaxLength(50)]
        public string Status { get; set; } = "Pending";

        public string? ErrorMessage { get; set; }

        [Required]
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAtUtc { get; set; }
    }
}
