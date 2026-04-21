namespace ChurchManagementSystem.Models
{
    public class Assignment
    {
        public int Id { get; set; }

        // Link to the Event
        public int ChurchEventId { get; set; }
        public ChurchEvent ChurchEvent { get; set; } // Navigation property

        // Link to the Volunteer
        public int VolunteerId { get; set; }
        public Volunteer Volunteer { get; set; } // Navigation property

        public string RoleDescription { get; set; }
        public string Status { get; set; } // "Pending" or "Confirmed"

        // The "Safety" flag for the robot
        public bool Reminder2hSent { get; set; }

        // Short code used for SMS confirmation (e.g. 4-digit)
        public string ShortCode { get; set; }
    }
}
