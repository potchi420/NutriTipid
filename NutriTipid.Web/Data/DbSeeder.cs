using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data.Entities;

namespace NutriTipid.Web.Data;

/// <summary>
/// Startup seeding that is not static data: the three roles and three development test accounts.
/// Lookup and food rows come from migrations (HasData), and migrations are never applied automatically.
/// </summary>
public static class DbSeeder
{
    private const string DevPasswordKey = "Seed:DevPassword";

    private static readonly (string Email, string Role, string DisplayName)[] DevAccounts =
    {
        ("student@nutritipid.test", AppRoles.Student, "Maria Santos"),
        ("clinic@nutritipid.test", AppRoles.Clinic, "University Clinic"),
        ("admin@nutritipid.test", AppRoles.Admin, "Administrator"),
    };

    public static async Task SeedAsync(IServiceProvider services)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("NutriTipid.DbSeeder");
        try
        {
            var db = services.GetRequiredService<AppDbContext>();
            var pending = await db.Database.GetPendingMigrationsAsync();
            if (pending.Any())
            {
                logger.LogWarning("Database has pending migrations ({Count}). Run 'dotnet ef database update', then restart. Seeding skipped.", pending.Count());
                return;
            }

            var roleManager = services.GetRequiredService<RoleManager<AppRole>>();
            foreach (var roleName in AppRoles.All)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    var made = await roleManager.CreateAsync(new AppRole(roleName));
                    if (!made.Succeeded)
                    {
                        logger.LogError("Could not create role {Role}: {Errors}", roleName, Describe(made));
                    }
                }
            }

            var password = services.GetRequiredService<IConfiguration>()[DevPasswordKey];
            if (string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning("Configuration key '{Key}' is not set, so the development test accounts were not created. Set it with 'dotnet user-secrets set \"{Key}\" \"<password>\"'.", DevPasswordKey, DevPasswordKey);
                return;
            }

            var userManager = services.GetRequiredService<UserManager<AppUser>>();
            foreach (var (email, role, displayName) in DevAccounts)
            {
                var user = await userManager.FindByEmailAsync(email);
                if (user == null)
                {
                    user = new AppUser
                    {
                        UserName = email,
                        Email = email,
                        EmailConfirmed = true,
                        CreatedAt = DateTime.UtcNow,
                        IsActive = true,
                        DisplayName = displayName,
                    };
                    var created = await userManager.CreateAsync(user, password);
                    if (!created.Succeeded)
                    {
                        logger.LogError("Could not create {Email}: {Errors}", email, Describe(created));
                        continue;
                    }
                    logger.LogInformation("Created development account {Email} in role {Role}.", email, role);
                }

                if (string.IsNullOrWhiteSpace(user.DisplayName))
                {
                    user.DisplayName = displayName;
                    await userManager.UpdateAsync(user);
                }

                if (!await userManager.IsInRoleAsync(user, role))
                {
                    var added = await userManager.AddToRoleAsync(user, role);
                    if (!added.Succeeded)
                    {
                        logger.LogError("Could not add {Email} to {Role}: {Errors}", email, role, Describe(added));
                    }
                }

                if (role == AppRoles.Student)
                {
                    await EnsureStudentProfileAsync(db, user, logger);
                }
            }
        }
        catch (Exception ex)
        {
            // Most likely the tables do not exist yet because the migration has not been applied.
            logger.LogWarning(ex, "Database seeding skipped. Have you run 'dotnet ef database update'?");
        }
    }

    // Mirrors the prototype's sample student (Maria): 21, female, 164 cm, 55 kg, light exercise, P100 a day.
    private static async Task EnsureStudentProfileAsync(AppDbContext db, AppUser user, ILogger logger)
    {
        if (await db.UserProfiles.AnyAsync(p => p.UserId == user.Id))
        {
            return;
        }

        var level = await db.ActivityLevels.FirstOrDefaultAsync(a => a.Code == "LIGHT");
        if (level == null)
        {
            logger.LogWarning("ActivityLevel seed rows are missing, so the student test profile was not created.");
            return;
        }

        db.UserProfiles.Add(new UserProfile
        {
            UserId = user.Id,
            Age = 21,
            Sex = "Female",
            HeightCm = 164m,
            WeightKg = 55m,
            TargetKg = 55m,
            ActivityLevelId = level.ActivityLevelId,
            DailyBudget = 100m,
            CalorieGoal = "Maintain",
            CalorieTarget = 1800,
            ClinicAccess = true,
        });
        await db.SaveChangesAsync();
        logger.LogInformation("Created student test profile for {Email}.", user.Email);
    }

    private static string Describe(IdentityResult result)
    {
        return string.Join("; ", result.Errors.Select(e => e.Description));
    }
}
