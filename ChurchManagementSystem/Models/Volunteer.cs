using System.ComponentModel.DataAnnotations;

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

        // Email property retained in the model to avoid build-time references from other parts of the app,
        // but it is hidden from scaffolding and the UI. Do not use email for volunteer workflows.
        [System.ComponentModel.DataAnnotations.ScaffoldColumn(false)]
        public string? Email { get; set; }

        public string FullName => $"{FirstName} {LastName}";
    }
}
