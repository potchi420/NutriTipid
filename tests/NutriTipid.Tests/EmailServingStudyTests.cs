using NutriTipid.Web.Data.Seed;
using NutriTipid.Web.Services;
using Xunit;

namespace NutriTipid.Tests;

/// <summary>The password key limits, serving rules and the study export's groups.</summary>
public class EmailServingStudyTests
{
    private static readonly DateTime Now = new(2026, 12, 26, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void One_key_a_minute_per_address()
    {
        var t = new KeyThrottle();
        Assert.Null(t.Refuse("a@pcu.edu.ph", "1", Now));
        Assert.Equal(KeyThrottle.TooSoon, t.Refuse(" A@pcu.edu.ph", "2", Now.AddSeconds(59)));
        Assert.Null(t.Refuse("b@pcu.edu.ph", "1", Now));
        Assert.Null(t.Refuse("a@pcu.edu.ph", "1", Now.AddSeconds(60)));
    }

    [Fact]
    public void Five_keys_an_hour_per_address()
    {
        var t = new KeyThrottle();
        for (var i = 0; i < 5; i++) Assert.Null(t.Refuse("a@pcu.edu.ph", "1", Now.AddMinutes(i * 2)));
        Assert.Equal(KeyThrottle.TooMany, t.Refuse("a@pcu.edu.ph", "1", Now.AddMinutes(20)));
        Assert.Null(t.Refuse("a@pcu.edu.ph", "1", Now.AddMinutes(61)));
    }

    [Fact]
    public void Sixty_keys_an_hour_per_visitor()
    {
        var t = new KeyThrottle();
        for (var i = 0; i < 60; i++) Assert.Null(t.Refuse(i + "@pcu.edu.ph", "1", Now));
        Assert.Equal(KeyThrottle.TooMany, t.Refuse("x@pcu.edu.ph", "1", Now));
        Assert.Null(t.Refuse("x@pcu.edu.ph", "2", Now));
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("1 cup", 158.0, true)]
    [InlineData("", 0.0, true)]
    [InlineData("1 cup", -1.0, false)]
    [InlineData("1 cup", 2001.0, false)]
    [InlineData("1 cup", double.NaN, false)]
    public void Serving_rules(string? serving, double? grams, bool ok) => Assert.Equal(ok, BoardRules.ServingError(serving, grams) == null);

    [Fact]
    public void A_serving_has_a_length_limit()
    {
        Assert.Null(BoardRules.ServingError(new string('a', 80), null));
        Assert.NotNull(BoardRules.ServingError(new string('a', 81), null));
        Assert.Null(BoardRules.Serving("  "));
    }

    [Theory]
    [InlineData(18, "18-20")]
    [InlineData(20, "18-20")]
    [InlineData(21, "21-25")]
    [InlineData(25, "21-25")]
    [InlineData(35, "26-35")]
    [InlineData(36, "36 and over")]
    public void Ages_are_exported_as_a_range(int age, string group) => Assert.Equal(group, StudyExportService.AgeGroup(age));

    [Theory]
    [InlineData(50, 170, "underweight")]
    [InlineData(60, 165, "normal")]
    [InlineData(75, 165, "overweight")]
    [InlineData(90, 165, "obese")]
    public void Weight_is_exported_as_a_class(double kg, double cm, string expected) => Assert.Equal(expected, StudyExportService.BmiClass(kg, cm));

    [Fact]
    public void The_export_names_the_rule_not_the_condition()
    {
        Assert.Equal("none", StudyExportService.Rule(Array.Empty<string>()));
        Assert.Equal("maintenance", StudyExportService.Rule(new[] { "BLOCK_GOAL_CHANGE" }));
        Assert.Equal("maintenance and lower sodium", StudyExportService.Rule(new[] { "SODIUM_CAP_TIGHTEN", "MAINTAIN_IRON_BOOST" }));
    }

    /// <summary>Every condition the profiler can save that blocks a goal change does so in the calorie rule too.</summary>
    [Fact]
    public void Every_blocking_condition_holds_the_goal()
    {
        var n = new NutritionService();
        foreach (var c in LookupSeed.HealthConditions.Where(c => c.SolverAction == "BLOCK_GOAL_CHANGE"))
        {
            var p = new ProfileInput(Weight: 80, Height: 165, Goal: "lose", Conditions: new[] { c.Name });
            Assert.Equal("hold", n.HealthGoal(p, "lose"));
            Assert.Equal(c.Name, n.HealthHold(p));
        }
    }
}
