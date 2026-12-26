using Methi.Services.Catalog.Editing;

namespace Methi.Services.Catalog.Tests;

public class RulesTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("Tea", true)]
    [InlineData("", false)]
    [InlineData(" \t", false)]
    public void A_text_may_be_missing_but_not_blank(string? text, bool expected) =>
        Assert.Equal(expected, new NotBlankAttribute().IsValid(text));

    [Theory]
    [InlineData("10", true)]
    [InlineData("10.55", true)]
    [InlineData("10.550", true)]
    [InlineData("10.555", false)]
    public void A_price_has_at_most_two_decimals(string price, bool expected) =>
        Assert.Equal(
            expected,
            new TwoDecimalsAttribute().IsValid(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void A_price_may_be_missing() => Assert.True(new TwoDecimalsAttribute().IsValid(null));
}
