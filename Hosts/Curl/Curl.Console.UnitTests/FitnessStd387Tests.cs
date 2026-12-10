using Curl.Cli;

namespace Curl.Console;

/// <summary>
/// Pins STD-387: <c>%{method}</c> of a transfer that failed before a request was sent comes from the options,
/// as libcurl's <c>CURLINFO_EFFECTIVE_METHOD</c> answers it.
/// </summary>
[TestClass]
public sealed class FitnessStd387Tests
{
    [TestMethod]
    [DataRow(new[] { "http://127.0.0.1:1/" }, false, "GET")]
    [DataRow(new[] { "-I", "http://127.0.0.1:1/" }, false, "HEAD")]
    [DataRow(new[] { "-d", "x", "http://127.0.0.1:1/" }, false, "POST")]
    [DataRow(new[] { "-G", "-d", "x", "http://127.0.0.1:1/" }, false, "GET")]
    [DataRow(new[] { "-F", "a=b", "http://127.0.0.1:1/" }, false, "POST")]
    [DataRow(new[] { "-X", "FOO", "http://127.0.0.1:1/" }, false, "FOO")]
    [DataRow(new[] { "http://127.0.0.1:1/x" }, true, "PUT")]
    public void RequestMethodOf_Options_AnswersLibcurlsMethod(string[] arguments, bool uploads, string expected)
    {
        CommandLineOptions options = CommandLineParser.Parse(arguments, _ => true).Options!;

        Assert.AreEqual(expected, CurlCommandRunner.RequestMethodOf(options, uploads));
    }
}
