namespace Curl.Core;

/// <summary>
/// Runs this assembly's tests under a UTF-8 locale, whatever the machine's. Off Windows curl refuses a host name that
/// is not ASCII under the POSIX locale with exit 3 (measured with curl 8.18.0 on Ubuntu under <c>LC_ALL=POSIX</c> and
/// with no locale set, BL-7100), and Curl does the same (CGR-238), so the tests here that follow or proxy such a host
/// would otherwise depend on the machine. <c>Curl.Protocol.Abstractions.UnitTests</c> pins the POSIX answer.
/// </summary>
[TestClass]
public static class Utf8LocaleForTests
{
    [AssemblyInitialize]
    public static void SetUtf8Locale(TestContext context) => Environment.SetEnvironmentVariable("LC_ALL", "C.UTF-8");
}
