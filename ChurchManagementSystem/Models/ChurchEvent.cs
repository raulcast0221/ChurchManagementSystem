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

        public int? MaxVolunteers { get; set; }
        public string? Notes { get; set; }
        public string? Department { get; set; }

        public string? CreatedByUserId { get; set; }

        public virtual ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
    }
}