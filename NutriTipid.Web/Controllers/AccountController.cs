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
    private const string ConfirmPurpose = "ConfirmEmail";
    private const string ConfirmPage = "/confirm-email";
    private const string KeyPrefix = "NT-";
    private const string DeactivatedMessage = "This account is deactivated. Contact the administrator.";
    private const string RemovedMessage = "This account was removed. Contact the administrator.";
    private const string EmailMessage = "Enter a valid email address to continue.";
    private const string KeyMismatchMessage = "That key does not match or has expired. Use the newest email from NutriTipid.";
    private const string TryLaterMessage = "Too many attempts. Try again in a few minutes.";
    private const string KeySentMessage = "If that email has an account, a key is on its way.";
    private const string NoEmailMessage = "Emails cannot be sent right now. Contact the administrator.";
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

    [HttpGet("confirm-email")]
    public IActionResult ConfirmEmail()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect(HomeFor(User));
        }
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

        // An email that was never confirmed cannot sign in. Only the right password gets a new key.
        if (!user.EmailConfirmed)
        {
            if (await _users.IsLockedOutAsync(user))
            {
                return Json(AuthResult.Fail(TryLaterMessage, "password"));
            }
            if (!await _users.CheckPasswordAsync(user, pass))
            {
                await _users.AccessFailedAsync(user);
                return Json(wrong);
            }
            if (EmailsOff())
            {
                return Json(AuthResult.Fail(NoEmailMessage));
            }
            // Refused = a key went out moments ago, that one still works.
            if (Throttled(user.Email!) == null)
            {
                await SendConfirmKeyAsync(user);
            }
            return Json(AuthResult.Success("One more step. Confirm your email first...", ConfirmPage));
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
        var user = await _users.FindByEmailAsync(mail);
        // A sign-up that was never confirmed can be started again, so nobody can block an address they do not own.
        // It never signed in, so it holds no data.
        var again = user != null && !user.EmailConfirmed && user.IsActive && user.RemovedAt == null
            && !await _db.UserProfiles.AnyAsync(p => p.UserId == user.Id);
        if (user != null && !again)
        {
            return Json(taken);
        }
        if (EmailsOff())
        {
            return Json(AuthResult.Fail(NoEmailMessage));
        }
        var refused = Throttled(mail);
        if (refused != null)
        {
            return Json(AuthResult.Fail(refused));
        }

        if (user != null)
        {
            user.DisplayName = fullName;
            var token = await _users.GeneratePasswordResetTokenAsync(user);
            // Also makes the keys sent before this one useless.
            var replaced = await _users.ResetPasswordAsync(user, token, pass);
            if (!replaced.Succeeded)
            {
                return Json(AuthResult.Fail(replaced.Errors.FirstOrDefault()?.Description ?? GenericMessage));
            }
        }
        else
        {
            user = new AppUser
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
                return Json(duplicate ? taken : AuthResult.Fail(created.Errors.FirstOrDefault()?.Description ?? GenericMessage));
            }

            var added = await _users.AddToRoleAsync(user, AppRoles.Student);
            if (!added.Succeeded)
            {
                // No half-made accounts: without the Student role the user could not open any page.
                await _users.DeleteAsync(user);
                return Json(AuthResult.Fail(GenericMessage));
            }
        }

        await SendConfirmKeyAsync(user);
        return Json(AuthResult.Success("Almost done. Confirm your email...", ConfirmPage));
    }

    // ---------- confirm email ----------

    [HttpPost("confirm-email")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmSubmit([FromBody] ResetRequest? req)
    {
        var mail = (req?.Email ?? string.Empty).Trim();
        if (!EmailPattern.IsMatch(mail))
        {
            return Json(AuthResult.Fail(EmailMessage, "email"));
        }
        var mismatch = AuthResult.Fail(KeyMismatchMessage, "key");
        var user = await _users.FindByEmailAsync(mail);
        if (user == null || user.EmailConfirmed || !user.IsActive || user.RemovedAt != null)
        {
            return Json(mismatch);
        }
        if (await _users.IsLockedOutAsync(user))
        {
            return Json(AuthResult.Fail(TryLaterMessage, "key"));
        }
        if (!await KeyIsRightAsync(user, ConfirmPurpose, req?.Key))
        {
            await _users.AccessFailedAsync(user);
            return Json(mismatch);
        }

        user.EmailConfirmed = true;
        user.AccessFailedCount = 0;
        var saved = await _users.UpdateAsync(user);
        if (!saved.Succeeded)
        {
            return Json(AuthResult.Fail(GenericMessage));
        }
        await _signIn.SignInAsync(user, true);
        return Json(AuthResult.Success("Email confirmed. Setting up your first week...", "/onboard"));
    }

    [HttpPost("confirm-email/resend")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmResend([FromBody] ForgotKeyRequest? req)
    {
        var mail = (req?.Email ?? string.Empty).Trim();
        if (!EmailPattern.IsMatch(mail))
        {
            return Json(AuthResult.Fail(EmailMessage, "email"));
        }
        if (EmailsOff())
        {
            return Json(AuthResult.Fail(NoEmailMessage));
        }
        var refused = Throttled(mail);
        if (refused != null)
        {
            return Json(AuthResult.Fail(refused));
        }
        // Same answer for an address with nothing to confirm.
        var user = await _users.FindByEmailAsync(mail);
        if (user != null && !user.EmailConfirmed && user.IsActive && user.RemovedAt == null)
        {
            await SendConfirmKeyAsync(user);
        }
        return Json(AuthResult.Success("A new key is on its way."));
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
        if (EmailsOff())
        {
            return Json(AuthResult.Fail(NoEmailMessage));
        }
        var refused = Throttled(mail);
        if (refused != null)
        {
            return Json(AuthResult.Fail(refused));
        }

        // The answer is the same for an unknown email. The key itself never goes to the page.
        if (user != null)
        {
            await SendKeyAsync(user, ResetPurpose, "Your NutriTipid password key",
                "Someone asked to reset the password of your NutriTipid account. Your temporary key is:",
                "If you did not ask for it, ignore this email and your password stays the same.");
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

        var valid = await KeyIsRightAsync(user, ResetPurpose, req.Key);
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
        if (!user.EmailConfirmed)
        {
            // The key came from that inbox, so the address is proven too.
            user.EmailConfirmed = true;
            await _users.UpdateAsync(user);
        }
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

    private bool EmailsOff()
    {
        if (_email.Configured || _env.IsDevelopment()) return false;
        _logger.LogError("An email key was asked for, but the Email settings are empty (see DB-SETUP.md).");
        return true;
    }

    /// <summary>The message when this address or visitor asked for too many keys, else null (and it counts).</summary>
    private string? Throttled(string mail) => _throttle.Refuse(mail, HttpContext.Connection.RemoteIpAddress?.ToString(), DateTime.UtcNow);

    private Task SendConfirmKeyAsync(AppUser user) => SendKeyAsync(user, ConfirmPurpose, "Confirm your NutriTipid email",
        "Enter this key in NutriTipid to confirm your email:",
        "If you did not sign up for NutriTipid, ignore this email.");

    private async Task SendKeyAsync(AppUser user, string purpose, string subject, string before, string after)
    {
        var key = KeyPrefix + await _users.GenerateUserTokenAsync(user, TokenOptions.DefaultEmailProvider, purpose);
        if (_email.Configured)
        {
            _emails.Add(new EmailMessage(user.Email!, subject, "Hello,\n\n" + before + "\n\n    " + key +
                "\n\nIt works for 5 minutes. " + after + " Never give the key to anyone, the NutriTipid team will not ask for it.\n\nNutriTipid"));
        }
        else
        {
            _logger.LogWarning("Email is not set up. {Subject}, key for {Email}: {Key}", subject, user.Email, key);
        }
    }

    private async Task<bool> KeyIsRightAsync(AppUser user, string purpose, string? input)
    {
        var key = (input ?? string.Empty).Trim().ToUpperInvariant();
        var digits = key.StartsWith(KeyPrefix, StringComparison.Ordinal) ? key.Substring(KeyPrefix.Length) : key;
        return digits.Length == 6 && await _users.VerifyUserTokenAsync(user, TokenOptions.DefaultEmailProvider, purpose, digits);
    }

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
