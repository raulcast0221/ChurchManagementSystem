using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ChurchManagementSystem.Models;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ChurchManagementSystem.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // Use SINGULAR names here so your existing controllers don't break
        public DbSet<Volunteer> Volunteer { get; set; }
        public DbSet<ChurchEvent> ChurchEvent { get; set; }
        public DbSet<Assignment> Assignment { get; set; }
        public DbSet<SmsLog> SmsLog { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.ConfigureWarnings(w =>
                w.Ignore(RelationalEventId.PendingModelChangesWarning));
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // This ensures the code looks for the correct table names in SQL
            modelBuilder.Entity<Volunteer>().ToTable("Volunteer");
            modelBuilder.Entity<ChurchEvent>().ToTable("ChurchEvent");
            modelBuilder.Entity<Assignment>().ToTable("Assignment");
            modelBuilder.Entity<SmsLog>().ToTable("SmsLog");

            modelBuilder.Entity<Assignment>().HasIndex(a => a.ShortCode).IsUnique();
        }
    }
}