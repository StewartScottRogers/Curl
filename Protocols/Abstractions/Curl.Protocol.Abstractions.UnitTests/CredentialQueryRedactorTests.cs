namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="CredentialQueryRedactor" />.</summary>
[TestClass]
public sealed class CredentialQueryRedactorTests
{
    [TestMethod]
    [DataRow("/k9?access_token=SECRET", "/k9?access_token=REDACTED")]
    [DataRow("http://h/p?a=1&token=SECRET&b=2#f", "http://h/p?a=1&token=REDACTED&b=2#f")]
    [DataRow("http://h/p?API_KEY=x&flag&=y&q=a=b", "http://h/p?API_KEY=REDACTED&flag&=y&q=a=b")]
    [DataRow("http://h/p#access_token=x", "http://h/p#access_token=x")]
    [DataRow("/k9?key=KEYSECRET&code=CODESECRET&access_token=ATSECRET&Access-Token=D", "/k9?key=REDACTED&code=REDACTED&access_token=REDACTED&Access-Token=REDACTED")]
    [DataRow("/p?ACCESS_TOKEN=U&authToken=A&Access_Key=K&keyboard=1&codec=2", "/p?ACCESS_TOKEN=REDACTED&authToken=REDACTED&Access_Key=REDACTED&keyboard=1&codec=2")]
    [DataRow("http://h/p", "http://h/p")]
    public void Redacted_Reference_ReplacesOnlyCredentialQueryValues(string reference, string expected)
    {
        Assert.AreEqual(expected, CredentialQueryRedactor.Redacted(reference));
    }
}
