using Curl.Extension.Abstractions;

namespace Curl.Extension.OpenTelemetry.UnitTests;

/// <summary>EXT-171: <c>--otel-endpoint</c> must be an OTLP/HTTP URL, refused before any transfer (ADR-1134).</summary>
[TestClass]
public sealed class FitnessExt171Tests
{
    [TestMethod]
    [DataRow("notaurl")]
    [DataRow("ftp://x/")]
    [DataRow("")]
    public void HookFor_TheEndpointIsNotAnHttpOrHttpsUrl_RefusesNamingTheOptionAndTheValue(string endpoint)
    {
        var refused = Assert.ThrowsExactly<ArgumentException>(() => OpenTelemetryExtension.HookFor(Given(endpoint)));

        StringAssert.StartsWith(refused.Message, $"--otel-endpoint needs an http or https URL, not \"{endpoint}\"");
    }

    [TestMethod]
    [DataRow("http://localhost:4318/v1/traces")]
    [DataRow("https://collector/v1/traces")]
    public void HookFor_TheEndpointIsAnHttpOrHttpsUrl_GivesTheHook(string endpoint)
    {
        Assert.IsNotNull(OpenTelemetryExtension.HookFor(Given(endpoint)));
    }

    private static ExtensionOptionValues Given(string endpoint) =>
        new(new Dictionary<string, string> { [OpenTelemetryExtension.Option.Name] = endpoint });
}
