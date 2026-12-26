namespace NutriTipid.Web.Models;

/// <summary>Body of POST /login. ReturnUrl is optional and only used when it is a local path.</summary>
public class LoginRequest
{
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? ReturnUrl { get; set; }
}

/// <summary>Body of POST /signup. Terms, Privacy and AgreeAll are the three consent boxes.</summary>
public class SignupRequest
{
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? Confirm { get; set; }
    public bool Terms { get; set; }
    public bool Privacy { get; set; }
    public bool AgreeAll { get; set; }
}

/// <summary>Body of POST /forgot-password/request.</summary>
public class ForgotKeyRequest
{
    public string? Email { get; set; }
}

/// <summary>Body of POST /forgot-password/reset and /confirm-email. Key is the "NT-123456" text from the email.</summary>
public class ResetRequest
{
    public string? Email { get; set; }
    public string? Key { get; set; }
    public string? NewPassword { get; set; }
    public string? ConfirmPassword { get; set; }
}

/// <summary>
/// JSON answer of every auth endpoint. Field names the input to focus on failure,
/// Redirect is where the page should go on success.
/// </summary>
public class AuthResult
{
    public bool Ok { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Field { get; set; }
    public string? Redirect { get; set; }

    public static AuthResult Fail(string message, string? field = null)
    {
        return new AuthResult { Ok = false, Message = message, Field = field };
    }

    public static AuthResult Success(string message, string? redirect = null)
    {
        return new AuthResult { Ok = true, Message = message, Redirect = redirect };
    }
}

/// <summary>Bodies of the account settings page: /api/account/name, /password and /delete.</summary>
public class SettingsRequest
{
    public string? Name { get; set; }
    public string? Password { get; set; }
    public string? NewPassword { get; set; }
    public string? ConfirmPassword { get; set; }
}
