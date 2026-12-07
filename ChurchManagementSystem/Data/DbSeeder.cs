using Microsoft.AspNetCore.Identity;
using System.Security.Claims;

namespace ChurchManagementSystem.Data
{
    public static class DbSeeder
    {
        public static async Task SeedRolesAndAdminAsync(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<IdentityUser>>();

            // 1. Define Roles
            string[] roles = { "Admin", "DepartmentHead", "Volunteer" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // 2. Create Alex Zapata's Admin Account
            string adminEmail = "alex@alientodevida.com";
            var adminUser = await userManager.FindByEmailAsync(adminEmail);

            if (adminUser == null)
            {
                var newAdmin = new IdentityUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(newAdmin, "ADV.Alex2026!");

                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(newAdmin, "Admin");
                    await userManager.AddClaimAsync(newAdmin, new Claim("FirstName", "Alex"));
                }
            }
            else
            {
                // Make sure claim exists even if account already existed
                var claims = await userManager.GetClaimsAsync(adminUser);
                if (!claims.Any(c => c.Type == "FirstName"))
                    await userManager.AddClaimAsync(adminUser, new Claim("FirstName", "Alex"));
            }

            // 3. Seed Department Head Accounts
            var departmentHeads = new[]
            {
                new { Email = "ujieres@alientodevida.com",    Password = "ADV.Ujieres2026!",    FirstName = "Ujieres" },
                new { Email = "cocina@alientodevida.com",     Password = "ADV.Cocina2026!",     FirstName = "Xochil" },
                new { Email = "maestras@alientodevida.com",   Password = "ADV.Maestras2026!",   FirstName = "Elizabeth" },
                new { Email = "multimedia@alientodevida.com", Password = "ADV.Multimedia2026!", FirstName = "Giovanni" },
                new { Email = "misiones@alientodevida.com",   Password = "ADV.Misiones2026!",   FirstName = "Kathy" },
            };

            foreach (var dh in departmentHeads)
            {
                var existing = await userManager.FindByEmailAsync(dh.Email);
                if (existing == null)
                {
                    var newDH = new IdentityUser
                    {
                        UserName = dh.Email,
                        Email = dh.Email,
                        EmailConfirmed = true
                    };

                    var result = await userManager.CreateAsync(newDH, dh.Password);
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(newDH, "DepartmentHead");
                        await userManager.AddClaimAsync(newDH, new Claim("FirstName", dh.FirstName));
                    }
                }
                else
                {
                    var claims = await userManager.GetClaimsAsync(existing);
                    if (!claims.Any(c => c.Type == "FirstName"))
                        await userManager.AddClaimAsync(existing, new Claim("FirstName", dh.FirstName));
                }
            }

            // 4. Remove old admin account if it exists
            var oldAdmin = await userManager.FindByEmailAsync("admin@alientodevida.com");
            if (oldAdmin != null)
            {
                await userManager.DeleteAsync(oldAdmin);
            }
        }
    }
}
