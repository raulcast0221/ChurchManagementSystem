using System;

namespace ChurchManagementSystem.Models
{
    public class VolunteerEngagementViewModel
    {
        public int VolunteerId { get; set; }
        public string FullName { get; set; } = null!;
        public int TotalShifts { get; set; }
        public int ConfirmedShifts { get; set; }
        public double ReliabilityRate { get; set; }

        // This is the "Analytics" part: Color-coded health status
        public string HealthStatus { get; set; } = null!;
        public DateTime? LastServed { get; set; }
    }
}