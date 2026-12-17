using NutriTipid.Web.Data;
using NutriTipid.Web.Services;
using Xunit;

namespace NutriTipid.Tests;

/// <summary>Pure rules of the admin console.</summary>
public class AccountRulesTests
{
    [Theory]
    [InlineData("Student", AppRoles.Student)]
    [InlineData("Clinic viewer", AppRoles.Clinic)]
    [InlineData("clinic", AppRoles.Clinic)]
    [InlineData("Admin", AppRoles.Admin)]
    [InlineData(" admin ", AppRoles.Admin)]
    public void Roles_from_the_console_labels(string input, string expected)
    {
        Assert.Equal(expected, AccountRules.RoleFromInput(input));
    }

    [Fact]
    public void Unknown_roles_are_refused()
    {
        Assert.Null(AccountRules.RoleFromInput("Root"));
        Assert.Null(AccountRules.RoleFromInput(null));
    }

    [Fact]
    public void Role_labels_match_the_console_dropdown()
    {
        Assert.Equal("Student", AccountRules.RoleLabel(AppRoles.Student));
        Assert.Equal("Clinic viewer", AccountRules.RoleLabel(AppRoles.Clinic));
        Assert.Equal("Admin", AccountRules.RoleLabel(AppRoles.Admin));
    }

    [Fact]
    public void Primary_role_is_the_strongest_one()
    {
        Assert.Equal(AppRoles.Student, AccountRules.PrimaryRole(new string?[0]));
        Assert.Equal(AppRoles.Clinic, AccountRules.PrimaryRole(new string?[] { AppRoles.Student, AppRoles.Clinic }));
        Assert.Equal(AppRoles.Admin, AccountRules.PrimaryRole(new string?[] { AppRoles.Clinic, AppRoles.Admin, null }));
    }

    [Fact]
    public void Display_name_falls_back_to_the_email_local_part()
    {
        Assert.Equal("Maria Santos", AccountRules.DisplayName("Maria Santos", "m@x.test"));
        Assert.Equal("Maria santos", AccountRules.DisplayName(null, "maria.santos@x.test"));
        Assert.Equal("Juan dela cruz", AccountRules.DisplayName("  ", "juan_dela.cruz@x.test"));
        Assert.Equal("Member", AccountRules.DisplayName(null, null));
    }

    [Fact]
    public void Search_matches_name_email_or_role_without_case()
    {
        Assert.True(AccountRules.Matches("Maria Santos", "maria@x.test", "Student", ""));
        Assert.True(AccountRules.Matches("Maria Santos", "maria@x.test", "Student", "SANTOS"));
        Assert.True(AccountRules.Matches("Maria Santos", "maria@x.test", "Student", "x.test"));
        Assert.True(AccountRules.Matches("University Clinic", "c@x.test", "Clinic viewer", "viewer"));
        Assert.False(AccountRules.Matches("Maria Santos", "maria@x.test", "Student", "admin"));
    }

    [Fact]
    public void An_admin_cannot_deactivate_or_remove_their_own_account()
    {
        Assert.Equal(AccountRules.SelfDeactivateMessage, AccountRules.SelfDeactivateError(7, 7));
        Assert.Null(AccountRules.SelfDeactivateError(7, 8));
        Assert.Equal(AccountRules.SelfRemoveMessage, AccountRules.SelfRemoveError(7, 7));
        Assert.Null(AccountRules.SelfRemoveError(7, 8));
    }

    [Fact]
    public void An_admin_cannot_demote_themselves_but_can_demote_others()
    {
        Assert.Equal(AccountRules.SelfRoleMessage, AccountRules.SelfRoleError(7, 7, AppRoles.Student));
        Assert.Equal(AccountRules.SelfRoleMessage, AccountRules.SelfRoleError(7, 7, AppRoles.Clinic));
        Assert.Null(AccountRules.SelfRoleError(7, 7, AppRoles.Admin));
        Assert.Null(AccountRules.SelfRoleError(7, 8, AppRoles.Student));
    }
}
