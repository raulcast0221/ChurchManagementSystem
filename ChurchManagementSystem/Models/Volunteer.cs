using System.ComponentModel.DataAnnotations;
using System.Collections.Generic; // Added for ICollection

namespace ChurchManagementSystem.Models
{
    public class Volunteer
    {
        public int Id { get; set; }

        [Required]
        public string FirstName { get; set; } = null!;

        [Required]
        public string LastName { get; set; } = null!;

        [Required, Phone]
        public string PhoneNumber { get; set; } = null!;

        public bool SmsOptIn { get; set; }

        [System.ComponentModel.DataAnnotations.ScaffoldColumn(false)]
        public string? Email { get; set; }

        public string FullName => $"{FirstName} {LastName}";

        // --- ADD THIS LINE ---
        // This is the "Navigation Property" that connects the data
        public virtual ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
    }
}
