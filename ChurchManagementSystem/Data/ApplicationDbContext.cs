using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ChurchManagementSystem.Models;

namespace ChurchManagementSystem.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // These lines tell the database to create tables for our Models
        public DbSet<Volunteer> Volunteer { get; set; }
        public DbSet<ChurchEvent> ChurchEvent { get; set; }
        public DbSet<Assignment> Assignment { get; set; }
        public DbSet<SmsLog> SmsLog { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // This ensures that even if our C# classes are singular, 
            // the database tables are named exactly what we expect.
            modelBuilder.Entity<Volunteer>().ToTable("Volunteer");
            modelBuilder.Entity<ChurchEvent>().ToTable("ChurchEvent");
            modelBuilder.Entity<Assignment>().ToTable("Assignment");
            // Ensure short codes are unique when present
            modelBuilder.Entity<Assignment>().HasIndex(a => a.ShortCode).IsUnique();
        }
    }
}