namespace ErpSync.Core;

public static class VatRateMapping
{
    public static char? ToLegacyCode(string vatRate) => vatRate.ToUpperInvariant() switch
    {
        "23" => 'A',
        "8" => 'B',
        "5" => 'C',
        "0" => 'D',
        "ZW" => 'E',
        _ => null,
    };
}