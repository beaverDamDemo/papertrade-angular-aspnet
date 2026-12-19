using AspNetDemoPortalAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace AspNetDemoPortalAPI.Data
{
    /// <summary>
    /// Creates an Admin user at startup from the SeedAdmin config section (Email, Username, Password).
    /// Does nothing if the section is not filled in. If the user already exists it is promoted to Admin;
    /// its password is never changed.
    /// </summary>
    public static class AdminSeeder
    {
        public static async Task SeedAsync(IServiceProvider services, IConfiguration config, ILogger logger)
        {
            var email = config["SeedAdmin:Email"];
            var password = config["SeedAdmin:Password"];
            var username = config["SeedAdmin:Username"];
            if (string.IsNullOrWhiteSpace(username))
                username = "admin";

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                logger.LogInformation("SeedAdmin is not configured; no admin user created.");
                return;
            }

            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DemoPortalContext>();

            try
            {
                var existing = await db.Users.SingleOrDefaultAsync(u => u.Email == email);
                if (existing == null)
                {
                    db.Users.Add(new User
                    {
                        Email = email,
                        Username = username,
                        PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                        Role = "Admin",
                        CreatedAt = DateTime.UtcNow
                    });
                    await db.SaveChangesAsync();
                    logger.LogInformation("Created admin user {Email}.", email);
                }
                else if (existing.Role != "Admin")
                {
                    existing.Role = "Admin";
                    await db.SaveChangesAsync();
                    logger.LogInformation("Promoted existing user {Email} to Admin.", email);
                }
            }
            catch (Exception ex)
            {
                // e.g. the database is unreachable or the tables do not exist yet: keep the app running
                logger.LogError(ex, "Could not seed the admin user.");
            }
        }
    }
}
