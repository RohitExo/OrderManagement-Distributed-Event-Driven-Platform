using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrderManagement.Entities.Models
{
    [Table("OutboxMessage", Schema = "dbo")]
    public class OutboxMessage
    {
        [Key]
        public long OutboxMessageId { get; set; }

        [Required]
        public Guid MessageId { get; set; }

        [Required]
        [MaxLength(200)]
        public string MessageType { get; set; } = string.Empty;

        [Required]
        public string Body { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string Status { get; set; } = "Pending";

        [Required]
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime? ProcessedAtUtc { get; set; }

        public int RetryCount { get; set; }
    }
}
