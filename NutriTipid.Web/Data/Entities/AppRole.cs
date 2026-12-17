using Microsoft.AspNetCore.Identity;

namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// Login role (ASP.NET Identity role with an int key). Names: Student, Clinic, Admin.
/// </summary>
public class AppRole : IdentityRole<int>
{
    public AppRole()
    {
    }

    public AppRole(string roleName) : base(roleName)
    {
    }
}
