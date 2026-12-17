using NutriTipid.Web.Services;
using Xunit;

namespace NutriTipid.Tests;

/// <summary>The food board's pure validation rules, with the prototype's messages.</summary>
public class BoardRulesTests
{
    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(55)]
    [InlineData(9995)]
    public void Price_multiples_of_five_pass(double price)
    {
        Assert.Null(BoardRules.PriceError(price, false));
        Assert.Null(BoardRules.PriceError(price, true));
    }

    [Theory]
    [InlineData(12)]
    [InlineData(7)]
    [InlineData(5.5)]
    [InlineData(51)]
    public void Price_not_a_multiple_of_five_says_vendors_round(double price)
    {
        Assert.Equal("Vendors round to fives.", BoardRules.PriceError(price, false));
        Assert.Equal("Vendors round to fives.", BoardRules.PriceError(price, true));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Price_zero_or_negative_differs_between_editor_and_sheet(double price)
    {
        Assert.Equal("Use a peso amount.", BoardRules.PriceError(price, false));
        Assert.Equal("Vendors round to fives.", BoardRules.PriceError(price, true));
    }

    [Fact]
    public void Price_missing_or_not_a_number_is_refused()
    {
        Assert.Equal("Use a peso amount.", BoardRules.PriceError(null, false));
        Assert.Equal("Vendors round to fives.", BoardRules.PriceError(null, true));
        Assert.Equal("Use a peso amount.", BoardRules.PriceError(double.NaN, false));
        Assert.Equal("Vendors round to fives.", BoardRules.PriceError(double.PositiveInfinity, true));
    }

    [Fact]
    public void Price_above_the_column_limit_is_refused()
    {
        Assert.Equal(BoardRules.PriceTooHighMessage, BoardRules.PriceError(10000, true));
        Assert.Equal(BoardRules.PriceTooHighMessage, BoardRules.PriceError(100000, false));
    }

    [Fact]
    public void IsMultipleOfFive_needs_a_whole_number()
    {
        Assert.True(BoardRules.IsMultipleOfFive(0));
        Assert.True(BoardRules.IsMultipleOfFive(45));
        Assert.False(BoardRules.IsMultipleOfFive(45.5));
        Assert.False(BoardRules.IsMultipleOfFive(double.NaN));
    }

    [Fact]
    public void CleanName_trims_and_collapses_spaces()
    {
        Assert.Equal("Pork sisig", BoardRules.CleanName("  Pork   sisig \t"));
        Assert.Equal(string.Empty, BoardRules.CleanName(null));
        Assert.Equal(string.Empty, BoardRules.CleanName("   "));
    }

    [Fact]
    public void Dish_name_is_required()
    {
        Assert.Equal("Give the dish a name.", BoardRules.NameError(string.Empty, new string[0]));
        Assert.Equal("Give the dish a name.", BoardRules.NameError(null, new string[0]));
    }

    [Fact]
    public void Dish_name_must_be_new_without_regard_to_case()
    {
        var taken = new[] { "Lugaw", "Pork sinigang" };
        Assert.Equal("That name is already on the board.", BoardRules.NameError("lugaw", taken));
        Assert.Equal("That name is already on the board.", BoardRules.NameError("PORK SINIGANG", taken));
        Assert.Null(BoardRules.NameError("Lugaw special", taken));
    }

    [Fact]
    public void Dish_name_has_a_length_limit()
    {
        Assert.Null(BoardRules.NameError(new string('a', 60), new string[0]));
        Assert.Equal(BoardRules.NameTooLongMessage, BoardRules.NameError(new string('a', 61), new string[0]));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(250, 12)]
    [InlineData(9999, 9999)]
    public void Kcal_and_protein_whole_numbers_pass(double kcal, double protein)
    {
        Assert.Null(BoardRules.WholeError(kcal, protein));
    }

    [Theory]
    [InlineData(250.5, 12)]
    [InlineData(250, 12.2)]
    [InlineData(-1, 5)]
    [InlineData(100, -3)]
    public void Kcal_and_protein_must_be_whole_and_not_negative(double kcal, double protein)
    {
        Assert.Equal("kcal and protein need whole numbers.", BoardRules.WholeError(kcal, protein));
    }

    [Fact]
    public void Kcal_and_protein_missing_are_refused()
    {
        Assert.Equal("kcal and protein need whole numbers.", BoardRules.WholeError(null, 5));
        Assert.Equal("kcal and protein need whole numbers.", BoardRules.WholeError(100, null));
        Assert.Equal("kcal and protein need whole numbers.", BoardRules.WholeError(double.NaN, 5));
    }

    [Fact]
    public void Kcal_and_protein_above_the_limit_are_refused()
    {
        Assert.Equal(BoardRules.NutrientTooHighMessage, BoardRules.WholeError(10000, 5));
    }

    [Fact]
    public void Allergen_name_rules()
    {
        var existing = new[] { "Shellfish", "Fish", "Egg" };
        Assert.Equal("Give the allergen a name.", BoardRules.AllergenNameError(string.Empty, existing));
        Assert.Equal("Already in the lookup.", BoardRules.AllergenNameError("fish", existing));
        Assert.Equal("Already in the lookup.", BoardRules.AllergenNameError("EGG", existing));
        Assert.Equal(BoardRules.AllergenTooLongMessage, BoardRules.AllergenNameError(new string('x', 51), existing));
        Assert.Null(BoardRules.AllergenNameError("Sesame", existing));
    }

    [Theory]
    [InlineData("Rice meal", "rice")]
    [InlineData("Egg", "egg")]
    [InlineData("Vegetable", "veggie")]
    [InlineData("Ulam", "ulam")]
    [InlineData("Seafood", "seafood")]
    [InlineData("Snack", "snack")]
    [InlineData("anything else", "ulam")]
    public void Category_names_map_to_the_foods_js_keys(string name, string key)
    {
        Assert.Equal(key, BoardRules.CatKey(name));
    }

    [Theory]
    [InlineData("rice", "Rice meal")]
    [InlineData("snack", "Snack")]
    [InlineData("ulam", "Ulam")]
    [InlineData("veggie", "Ulam")]
    [InlineData("egg", "Ulam")]
    [InlineData("seafood", "Ulam")]
    public void Category_keys_show_the_three_sheet_labels(string key, string label)
    {
        Assert.Equal(label, BoardRules.CatLabel(key));
    }

    [Fact]
    public void Sheet_labels_map_back_to_category_names()
    {
        Assert.Equal("Ulam", BoardRules.CategoryNameForLabel("Ulam"));
        Assert.Equal("Rice meal", BoardRules.CategoryNameForLabel("rice meal"));
        Assert.Equal("Snack", BoardRules.CategoryNameForLabel("Snack"));
        Assert.Null(BoardRules.CategoryNameForLabel("Dessert"));
        Assert.Null(BoardRules.CategoryNameForLabel(null));
    }

    [Fact]
    public void Nutrient_source_choice_picks_source_and_data_method()
    {
        Assert.Equal(("PhilFCT", "Direct"), BoardRules.SourceFor("PhilFCT")!.Value);
        Assert.Equal(("FNRI", "Direct"), BoardRules.SourceFor("fnri")!.Value);
        Assert.Equal(("USDA", "Direct"), BoardRules.SourceFor("USDA")!.Value);
        Assert.Equal(("Surveyed", "Estimate"), BoardRules.SourceFor("Computed")!.Value);
        Assert.Equal(("Surveyed", "Estimate"), BoardRules.SourceFor(null)!.Value);
        Assert.Null(BoardRules.SourceFor("Wikipedia"));
    }

    [Fact]
    public void Only_the_three_tables_get_a_badge()
    {
        Assert.Equal("PhilFCT", BoardRules.TableSource("PhilFCT"));
        Assert.Null(BoardRules.TableSource("Computed"));
        Assert.Null(BoardRules.TableSource("Surveyed"));
        Assert.Null(BoardRules.TableSource("Estimate"));
    }
}
