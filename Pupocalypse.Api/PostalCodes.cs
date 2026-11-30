
using System.Text.RegularExpressions;

namespace Pupocalypse.Api;

public static partial class PostalCodes
{
    [GeneratedRegex(@"^\d{5}(?:-\d{4})?$", RegexOptions.CultureInvariant)]
    private static partial Regex UsZip();

    [GeneratedRegex(@"^[ABCEGHJ-NPRSTVXY]\d[ABCEGHJ-NPRSTV-Z]\s?\d[ABCEGHJ-NPRSTV-Z]\d$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CanadianPostal();

    public static bool IsValid(string? postalCode)
    {
        if (string.IsNullOrWhiteSpace(postalCode))
        {
            return false;
        }

        var value = postalCode.Trim();
        return UsZip().IsMatch(value) || CanadianPostal().IsMatch(value);
    }
}
