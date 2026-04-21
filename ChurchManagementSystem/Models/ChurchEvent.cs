using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ChurchManagementSystem.Models
{
    public class ChurchEvent
    {
        public int Id { get; set; }

        [Required]
        public string MinistryName { get; set; } = string.Empty;

        [Required]
        public DateTime EventDate { get; set; }

        public string? Location { get; set; }

        public string? CreatedByUserId { get; set; }

        // Line 26: This must be INSIDE the ChurchEvent curly braces
        public virtual ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
    }
} // This last bracket closes the Namespace