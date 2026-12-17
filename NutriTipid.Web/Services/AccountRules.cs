using NutriTipid.Web.Data;

namespace NutriTipid.Web.Services;

/// <summary>Pure rules of the admin console: role labels, name fallback, search, and the "not your own account" checks.</summary>
public static class AccountRules
{
    public const string SelfDeactivateMessage = "You can't deactivate your own account.";
    public const string SelfRemoveMessage = "You can't delete your own account.";
    public const string SelfRoleMessage = "You can't change your own role.";
    public const string UnknownRoleMessage = "Pick a role from the list.";
    public const string GoneMessage = "That account is no longer on the roster.";
    public const string RemovedActivateMessage = "A deleted account cannot be activated.";

    /// <summary>Identity role for what the console sends ("Student", "Clinic viewer", "Clinic", "Admin"), or null.</summary>
    public static string? RoleFromInput(string? input)
    {
        switch ((input ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "student":
                return AppRoles.Student;
            case "clinic":
            case "clinic viewer":
                return AppRoles.Clinic;
            case "admin":
                return AppRoles.Admin;
            default:
                return null;
        }
    }

    /// <summary>The label the console shows for an Identity role.</summary>
    public static string RoleLabel(string role)
    {
        return role == AppRoles.Admin ? "Admin" : role == AppRoles.Clinic ? "Clinic viewer" : "Student";
    }

    /// <summary>One role per user is the rule; if data ever holds several, the strongest one counts.</summary>
    public static string PrimaryRole(IEnumerable<string?> roles)
    {
        var list = roles.Where(r => r != null).ToList();
        if (list.Contains(AppRoles.Admin))
        {
            return AppRoles.Admin;
        }
        if (list.Contains(AppRoles.Clinic))
        {
            return AppRoles.Clinic;
        }
        return AppRoles.Student;
    }

    /// <summary>Full name, or the email's local part made readable (maria.santos becomes "Maria santos"), like the session bridge.</summary>
    public static string DisplayName(string? displayName, string? email)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return displayName.Trim();
        }
        var mail = email ?? string.Empty;
        var at = mail.IndexOf((char)64);
        var local = at >= 0 ? mail.Substring(0, at) : mail;
        if (local.Length == 0)
        {
            return "Member";
        }
        return char.ToUpperInvariant(local[0]) + local.Substring(1).Replace('.', ' ').Replace('_', ' ');
    }

    /// <summary>Search over name, email and role label, case-insensitive. An empty search matches everything.</summary>
    public static bool Matches(string name, string email, string roleLabel, string? query)
    {
        var q = (query ?? string.Empty).Trim();
        if (q.Length == 0)
        {
            return true;
        }
        var hay = name + " " + email + " " + roleLabel;
        return hay.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>Message when an admin tries to deactivate their own account, otherwise null.</summary>
    public static string? SelfDeactivateError(int actorId, int targetId)
    {
        return actorId == targetId ? SelfDeactivateMessage : null;
    }

    /// <summary>Message when an admin tries to remove their own account, otherwise null.</summary>
    public static string? SelfRemoveError(int actorId, int targetId)
    {
        return actorId == targetId ? SelfRemoveMessage : null;
    }

    /// <summary>Message when an admin tries to move their own account out of the Admin role, otherwise null.</summary>
    public static string? SelfRoleError(int actorId, int targetId, string newRole)
    {
        return actorId == targetId && newRole != AppRoles.Admin ? SelfRoleMessage : null;
    }
}
