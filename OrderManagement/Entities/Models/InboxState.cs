using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrderManagement.Entities.Models
{
    [Table("InboxState", Schema = "dbo")]
    public class InboxState
    {
        [Key]
        public long InboxStateId { get; set; }

        [Required]
        public Guid MessageId { get; set; }

        [Required]
        [MaxLength(200)]
        public string ConsumerId { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string Status { get; set; } = "Pending";

        public string? ErrorMessage { get; set; }

        [Required]
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime? ConsumedAtUtc { get; set; }
    }
}
