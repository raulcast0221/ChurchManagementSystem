using System;

namespace ChurchManagementSystem.Models
{
    public class SmsLog
    {
        public int Id { get; set; }
        public int? AssignmentId { get; set; }
        public int? VolunteerId { get; set; }
        public string PhoneNumber { get; set; }
        public string Message { get; set; }
        public string Direction { get; set; } // "Outbound" or "Inbound"
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
