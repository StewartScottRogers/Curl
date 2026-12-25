namespace Curl.Networking;

/// <summary>
/// For a test that expects a host name typed in Unicode to be converted to Punycode: off Windows that happens only in a UTF-8
/// locale, as curl's libidn2 converts from the locale's character set, so elsewhere the test does not run (BL-7350).
/// </summary>
internal static class Utf8Locale
{
    /// <summary>Ends the test as inconclusive, naming the locale, when the platform and locale convert no Unicode host name.</summary>
    public static void RequireToConvertUnicodeHostNames()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string locale = new[] { "LC_ALL", "LC_CTYPE", "LANG" }
            .Select(Environment.GetEnvironmentVariable)
            .FirstOrDefault(value => !string.IsNullOrEmpty(value)) ?? "C";
        if (!locale.Contains("UTF-8", StringComparison.OrdinalIgnoreCase) && !locale.Contains("UTF8", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Inconclusive($"The locale '{locale}' is not UTF-8, so a Unicode host name is not converted to Punycode, as with curl.");
        }
    }
}
