using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Controllers;

/// <summary>
/// Log in, sign up, forgot password, log out, access denied. The three auth pages post JSON with fetch
/// and send the antiforgery token in the RequestVerificationToken header (see Program.cs).
/// Messages match the wording of the prototype pages.
/// </summary>
[AllowAnonymous]
public class AccountController : Controller
{
    private const string ResetPurpose = "ResetPassword";
    private const string KeyPrefix = "NT-";
    private const string DeactivatedMessage = "This account is deactivated. Contact the administrator.";
    private const string RemovedMessage = "This account was removed. Contact the administrator.";
    private const string EmailMessage = "Enter a valid email address to continue.";
    private const string KeyMismatchMessage = "That key does not match or has expired. Use the newest email from NutriTipid.";
    private const string TryLaterMessage = "Too many attempts. Try again in a few minutes.";
    private const string KeySentMessage = "If that email has an account, a key is on its way.";
    private const string NoEmailMessage = "Password reset is not available right now. Contact the administrator.";
    private const string GenericMessage = "Something went wrong. Try again.";

    private static readonly Regex EmailPattern = new(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.Compiled);

    private readonly UserManager<AppUser> _users;
    private readonly SignInManager<AppUser> _signIn;
    private readonly AppDbContext _db;
    private readonly EmailQueue _emails;
    private readonly EmailOptions _email;
    private readonly KeyThrottle _throttle;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<AccountController> _logger;

    public AccountController(UserManager<AppUser> users, SignInManager<AppUser> signIn, AppDbContext db,
        EmailQueue emails, IOptions<EmailOptions> email, KeyThrottle throttle, IWebHostEnvironment env, ILogger<AccountController> logger)
    {
        _emails = emails;
        _email = email.Value;
        _throttle = throttle;
        _env = env;
        _logger = logger;
        _users = users;
        _signIn = signIn;
        _db = db;
    }

    // ---------- pages ----------

    [HttpGet("login")]
    public IActionResult Login()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect(HomeFor(User));
        }
        return View();
    }

    [HttpGet("signup")]
    public IActionResult Signup()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect(HomeFor(User));
        }
        return View();
    }

    [HttpGet("forgot-password")]
    public IActionResult ForgotPassword()
    {
        return View();
    }

    [HttpGet("access-denied")]
    public IActionResult AccessDenied()
    {
        var signedIn = User.Identity?.IsAuthenticated == true;
        ViewData["HomeUrl"] = signedIn ? HomeFor(User) : "/login";
        ViewData["HomeLabel"] = signedIn ? "Go to my home" : "Log in";
        return View();
    }

    // ---------- log in ----------

    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LoginSubmit([FromBody] LoginRequest? req)
    {
        if (req == null)
        {
            return Json(AuthResult.Fail(GenericMessage));
        }

        var mail = (req.Email ?? string.Empty).Trim();
        var pass = req.Password ?? string.Empty;

        if (!EmailPattern.IsMatch(mail))
        {
            return Json(AuthResult.Fail(EmailMessage, "email"));
        }
        if (pass.Length == 0)
        {
            return Json(AuthResult.Fail("Enter your password to continue.", "password"));
        }

        var user = await _users.FindByEmailAsync(mail);
        if (user != null && user.RemovedAt != null)
        {
            return Json(AuthResult.Fail(RemovedMessage, "email"));
        }
        if (user != null && !user.IsActive)
        {
            return Json(AuthResult.Fail(DeactivatedMessage, "email"));
        }

        var wrong = AuthResult.Fail("Email or password is incorrect.", "password");
        if (user == null)
        {
            return Json(wrong);
        }

        var result = await _signIn.PasswordSignInAsync(user, pass, true, true);
        if (result.IsLockedOut)
        {
            return Json(AuthResult.Fail(TryLaterMessage, "password"));
        }
        if (!result.Succeeded)
        {
            return Json(wrong);
        }

        var roles = await _users.GetRolesAsync(user);
        string home;
        string message;
        if (roles.Contains(AppRoles.Admin))
        {
            home = "/admin";
            message = "Welcome back. Taking you to your dashboard...";
        }
        else if (roles.Contains(AppRoles.Clinic))
        {
            home = "/clinic";
            message = "Welcome back. Opening your patient list...";
        }
        else if (await _db.UserProfiles.AnyAsync(p => p.UserId == user.Id))
        {
            home = "/dashboard";
            message = "Welcome back. Taking you to your dashboard...";
        }
        else
        {
            home = "/onboard";
            message = "Found you. Finishing first-time setup...";
        }

        var target = !string.IsNullOrEmpty(req.ReturnUrl) && Url.IsLocalUrl(req.ReturnUrl) ? req.ReturnUrl : home;
        return Json(AuthResult.Success(message, target));
    }

    // ---------- sign up ----------

    [HttpPost("signup")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SignupSubmit([FromBody] SignupRequest? req)
    {
        if (req == null)
        {
            return Json(AuthResult.Fail(GenericMessage));
        }

        var fullName = (req.Name ?? string.Empty).Trim();
        var mail = (req.Email ?? string.Empty).Trim();
        var pass = req.Password ?? string.Empty;
        var confirm = req.Confirm ?? string.Empty;

        if (fullName.Length == 0)
        {
            return Json(AuthResult.Fail("Enter your name to continue.", "name"));
        }
        if (fullName.Length > 100)
        {
            return Json(AuthResult.Fail("Name is too long. Use 100 characters or fewer.", "name"));
        }
        if (!EmailPattern.IsMatch(mail) || mail.Length > 100)
        {
            return Json(AuthResult.Fail(EmailMessage, "email"));
        }
        if (pass.Length < 6)
        {
            return Json(AuthResult.Fail("Password needs at least 6 characters.", "password"));
        }
        if (pass != confirm)
        {
            return Json(AuthResult.Fail("Passwords do not match. Repeat the same one below.", "confirm"));
        }
        if (!req.Terms)
        {
            return Json(AuthResult.Fail("Tick the Terms of Service box to continue.", "terms"));
        }
        if (!req.Privacy)
        {
            return Json(AuthResult.Fail("Tick the Privacy Policy box to continue.", "privacy"));
        }
        if (!req.AgreeAll)
        {
            return Json(AuthResult.Fail("Tick the box to confirm your account.", "agreeAll"));
        }

        var taken = AuthResult.Fail("An account with this email already exists. Log in instead.", "email");
        if (await _users.FindByEmailAsync(mail) != null)
        {
            return Json(taken);
        }

        var user = new AppUser
        {
            UserName = mail,
            Email = mail,
            DisplayName = fullName,
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
        };
        var created = await _users.CreateAsync(user, pass);
        if (!created.Succeeded)
        {
            var duplicate = created.Errors.Any(e => e.Code == "DuplicateEmail" || e.Code == "DuplicateUserName");
            if (duplicate)
            {
                return Json(taken);
            }
            var first = created.Errors.FirstOrDefault();
            return Json(AuthResult.Fail(first != null ? first.Description : GenericMessage));
        }

        var added = await _users.AddToRoleAsync(user, AppRoles.Student);
        if (!added.Succeeded)
        {
            // No half-made accounts: without the Student role the user could not open any page.
            await _users.DeleteAsync(user);
            return Json(AuthResult.Fail(GenericMessage));
        }

        await _signIn.SignInAsync(user, true);
        return Json(AuthResult.Success("Account created. Setting up your first week...", "/onboard"));
    }

    // ---------- forgot password ----------

    [HttpPost("forgot-password/request")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotKey([FromBody] ForgotKeyRequest? req)
    {
        if (req == null)
        {
            return Json(AuthResult.Fail(GenericMessage));
        }

        var mail = (req.Email ?? string.Empty).Trim();
        if (!EmailPattern.IsMatch(mail))
        {
            return Json(AuthResult.Fail(EmailMessage, "email"));
        }

        var user = await _users.FindByEmailAsync(mail);
        if (user != null && user.RemovedAt != null)
        {
            return Json(AuthResult.Fail(RemovedMessage, "email"));
        }
        if (user != null && !user.IsActive)
        {
            return Json(AuthResult.Fail(DeactivatedMessage, "email"));
        }

        // Without an email service only a developer on this computer can reset, from the app's output window.
        if (!_email.Configured && !_env.IsDevelopment())
        {
            _logger.LogError("Password reset was asked for, but the Email settings are empty (see DB-SETUP.md).");
            return Json(AuthResult.Fail(NoEmailMessage));
        }
        var refused = _throttle.Refuse(mail, HttpContext.Connection.RemoteIpAddress?.ToString(), DateTime.UtcNow);
        if (refused != null)
        {
            return Json(AuthResult.Fail(refused));
        }

        // The answer is the same for an unknown email. The key itself never goes to the page.
        if (user != null)
        {
            var key = KeyPrefix + await _users.GenerateUserTokenAsync(user, TokenOptions.DefaultEmailProvider, ResetPurpose);
            if (_email.Configured)
            {
                _emails.Add(new EmailMessage(user.Email!, "Your NutriTipid password key",
                    "Hello,\n\nSomeone asked to reset the password of your NutriTipid account. Your temporary key is:\n\n    " + key +
                    "\n\nIt works for 5 minutes. If you did not ask for it, ignore this email and your password stays the same. " +
                    "Never give the key to anyone, the NutriTipid team will not ask for it.\n\nNutriTipid"));
            }
            else
            {
                _logger.LogWarning("Email is not set up. Password key for {Email}: {Key}", user.Email, key);
            }
        }
        return Json(AuthResult.Success(_email.Configured ? KeySentMessage
            : KeySentMessage + " Email is not set up on this computer, so the key is in the app's output window."));
    }

    [HttpPost("forgot-password/reset")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotReset([FromBody] ResetRequest? req)
    {
        if (req == null)
        {
            return Json(AuthResult.Fail(GenericMessage));
        }

        var mail = (req.Email ?? string.Empty).Trim();
        var key = (req.Key ?? string.Empty).Trim().ToUpperInvariant();
        var p1 = req.NewPassword ?? string.Empty;
        var p2 = req.ConfirmPassword ?? string.Empty;

        var user = EmailPattern.IsMatch(mail) ? await _users.FindByEmailAsync(mail) : null;
        if (user != null && user.RemovedAt != null)
        {
            return Json(AuthResult.Fail(RemovedMessage));
        }
        if (user != null && !user.IsActive)
        {
            return Json(AuthResult.Fail(DeactivatedMessage));
        }

        var mismatch = AuthResult.Fail(KeyMismatchMessage, "key");
        if (user == null)
        {
            return Json(mismatch);
        }
        if (await _users.IsLockedOutAsync(user))
        {
            return Json(AuthResult.Fail(TryLaterMessage, "key"));
        }

        var digits = key.StartsWith(KeyPrefix, StringComparison.Ordinal) ? key.Substring(KeyPrefix.Length) : key;
        var valid = digits.Length == 6
            && await _users.VerifyUserTokenAsync(user, TokenOptions.DefaultEmailProvider, ResetPurpose, digits);
        if (!valid)
        {
            // Wrong guesses count toward the lockout so the 6 digits cannot be brute forced.
            await _users.AccessFailedAsync(user);
            return Json(mismatch);
        }

        if (p1.Length < 6)
        {
            return Json(AuthResult.Fail("New password needs at least 6 characters.", "newPass"));
        }
        if (p1 != p2)
        {
            return Json(AuthResult.Fail("Passwords do not match. Repeat the same one below.", "confirmPass"));
        }

        var token = await _users.GeneratePasswordResetTokenAsync(user);
        var reset = await _users.ResetPasswordAsync(user, token, p1);
        if (!reset.Succeeded)
        {
            var first = reset.Errors.FirstOrDefault();
            return Json(AuthResult.Fail(first != null ? first.Description : GenericMessage, "newPass"));
        }

        await _users.ResetAccessFailedCountAsync(user);
        if (_email.Configured)
        {
            _emails.Add(new EmailMessage(user.Email!, "Your NutriTipid password was changed",
                "Hello,\n\nThe password of your NutriTipid account was just changed. If this was not you, reset it again " +
                "right away and tell the administrator.\n\nNutriTipid"));
        }
        return Json(AuthResult.Success("Password reset complete. Use your new password next time."));
    }

    // ---------- log out ----------

    [HttpPost("logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        // Tiny page: clears the browser-side session keys, then goes to the landing page.
        return View("LoggedOut");
    }

    // ---------- helpers ----------

    private static string HomeFor(System.Security.Claims.ClaimsPrincipal user)
    {
        if (user.IsInRole(AppRoles.Admin))
        {
            return "/admin";
        }
        if (user.IsInRole(AppRoles.Clinic))
        {
            return "/clinic";
        }
        return "/dashboard";
    }
}
