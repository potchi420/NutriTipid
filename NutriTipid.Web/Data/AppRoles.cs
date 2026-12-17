namespace NutriTipid.Web.Data;

public static class AppRoles
{
    public const string Student = "Student";
    public const string Clinic = "Clinic";
    public const string Admin = "Admin";

    public static readonly string[] All = { Student, Clinic, Admin };
}
