using ErpSync.Core;

namespace ErpSync.UnitTests;

public class VatRateMappingTests
{
    [Theory]
    [InlineData("23", 'A')]
    [InlineData("8", 'B')]
    [InlineData("5", 'C')]
    [InlineData("0", 'D')]
    [InlineData("zw", 'E')]
    [InlineData("ZW", 'E')]
    [InlineData("Zw", 'E')]
    public void AC_1_9_Vat_rate_maps_to_its_legacy_code(string vatRate, char expected) =>
        Assert.Equal(expected, VatRateMapping.ToLegacyCode(vatRate));

    [Theory]
    [InlineData("7")]
    [InlineData("")]
    [InlineData("23%")]
    public void AC_1_8_Unknown_vat_rate_has_no_legacy_code(string vatRate) =>
        Assert.Null(VatRateMapping.ToLegacyCode(vatRate));
}