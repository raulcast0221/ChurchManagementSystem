using Microsoft.AspNetCore.Identity;

namespace ChurchManagementSystem.Data
{
    public static class DbSeeder
    {
        public static async Task SeedRolesAndAdminAsync(IServiceProvider serviceProvider)
        {
            // The Managers that handle the DB work for us
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<IdentityUser>>();

            // 1. Define the Roles for your ERP
            string[] roles = { "Admin", "DepartmentHead", "Volunteer" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // 2. Create the Master Admin Account
            // Replace this with your actual email
            string adminEmail = "admin@alientodevida.com";
            var adminUser = await userManager.FindByEmailAsync(adminEmail);

            if (adminUser == null)
            {
                var newAdmin = new IdentityUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    EmailConfirmed = true
                };

                // Use a strong password here for your first login
                var result = await userManager.CreateAsync(newAdmin, "Aliento2026!");

                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(newAdmin, "Admin");
                }
            }

            // 3. OPTIONAL: If you have a seeded volunteer account (by email), assign it the Volunteer role.
            // This is safe: if the account does not exist nothing happens.
            var volunteerEmail = "volunteer@alientodevida.com";
            var volunteerUser = await userManager.FindByEmailAsync(volunteerEmail);
            if (volunteerUser != null && !await userManager.IsInRoleAsync(volunteerUser, "Volunteer"))
            {
                await userManager.AddToRoleAsync(volunteerUser, "Volunteer");
            }
        }
    }
}
