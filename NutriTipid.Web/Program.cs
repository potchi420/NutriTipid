using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<NutritionService>();
builder.Services.AddScoped<FoodBoardService>();
builder.Services.AddScoped<PlannerService>();
builder.Services.Configure<OptimizerOptions>(builder.Configuration.GetSection("Optimizer"));
builder.Services.AddSingleton<OptimizerState>();
builder.Services.AddHttpClient<OptimizerClient>()
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(2) });
builder.Services.AddSingleton<ProgressService>();
builder.Services.AddScoped<StatsService>();
builder.Services.AddScoped<IntakeService>();
builder.Services.AddScoped<WeighInService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<ClinicService>();
builder.Services.AddScoped<StudyExportService>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddSingleton<EmailQueue>();
builder.Services.AddSingleton<KeyThrottle>();
builder.Services.AddHostedService<EmailWorker>();
builder.Services.AddScoped<AccountAdminService>();
builder.Services.AddRouting(options => options.LowercaseUrls = true);

// The database is required: accounts, roles and sessions live in it (see DB-SETUP.md).
var connectionString = builder.Configuration.GetConnectionString("NutriTipid");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "ConnectionStrings:NutriTipid is not set. The app needs its database to start. " +
        "Follow DB-SETUP.md (dotnet user-secrets set \"ConnectionStrings:NutriTipid\" \"...\").");
}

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

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/login";
    options.LogoutPath = "/logout";
    options.AccessDeniedPath = "/access-denied";
    options.Cookie.Name = "NutriTipid.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);

    // Keep Identity's own security stamp check and add one more after it: an account that is inactive or removed
    // right now is signed out on its next request (see Services/SessionGuard.cs).
    var stampCheck = options.Events.OnValidatePrincipal;
    options.Events.OnValidatePrincipal = async context =>
    {
        if (stampCheck != null)
        {
            await stampCheck(context);
        }
        await SessionGuard.RejectInactiveAsync(context);
    };
});

// Re-read the security stamp every minute (default is 30). An admin changing a role or deactivating or removing an
// account updates the stamp, so that user's open session ends within about a minute.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(1);
});

// The auth pages post JSON with fetch and send the antiforgery token in this header.
builder.Services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// A page that does not exist gets our own page. The JSON API keeps its bare status codes.
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute("/not-found"));

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedAsync(scope.ServiceProvider);
}

app.Run();
