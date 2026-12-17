using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddRouting(options => options.LowercaseUrls = true);

// The database is optional while the prototype pages still run client-side.
// Without ConnectionStrings:NutriTipid the app starts exactly as before (see DB-SETUP.md).
var connectionString = builder.Configuration.GetConnectionString("NutriTipid");
var databaseConfigured = !string.IsNullOrWhiteSpace(connectionString);

if (databaseConfigured)
{
    builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

    builder.Services
        .AddIdentity<AppUser, AppRole>(options =>
        {
            options.Password.RequiredLength = 6;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.User.RequireUniqueEmail = true;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders();
}

var app = builder.Build();

if (!databaseConfigured)
{
    app.Logger.LogWarning("ConnectionStrings:NutriTipid is not set. Running without the database, pages stay client-side. See DB-SETUP.md.");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

if (databaseConfigured)
{
    app.UseAuthentication();
    app.UseAuthorization();
}

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

if (databaseConfigured)
{
    using var scope = app.Services.CreateScope();
    await DbSeeder.SeedAsync(scope.ServiceProvider);
}

app.Run();
