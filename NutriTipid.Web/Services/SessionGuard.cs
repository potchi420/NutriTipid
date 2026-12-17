using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;

namespace NutriTipid.Web.Services;

/// <summary>
/// Second line of defence for live sessions. Identity's security stamp check (every minute, see Program.cs) already ends
/// a session after an admin changes a role or deactivates or removes an account. This check runs on every authenticated
/// request and signs out any account that is inactive or removed right now, so the block does not wait for the next stamp check.
/// </summary>
public static class SessionGuard
{
    public static async Task RejectInactiveAsync(CookieValidatePrincipalContext context)
    {
        if (context.Principal == null)
        {
            return;
        }
        var raw = context.Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var userId))
        {
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var allowed = await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.IsActive && u.RemovedAt == null);
        if (!allowed)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        }
    }
}
