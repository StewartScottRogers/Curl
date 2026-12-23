namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="CredentialQueryRedactor" />.</summary>
[TestClass]
public sealed class CredentialQueryRedactorTests
{
    [TestMethod]
    [DataRow("/k9?access_token=SECRET", "/k9?access_token=REDACTED")]
    [DataRow("http://h/p?a=1&token=SECRET&b=2#f", "http://h/p?a=1&token=REDACTED&b=2#f")]
    [DataRow("http://h/p?API_KEY=x&flag&=y&q=a=b", "http://h/p?API_KEY=REDACTED&flag&=y&q=a=b")]
    [DataRow("http://h/p#access_token=x&state=1", "http://h/p#access_token=REDACTED&state=1")]
    [DataRow("/k9?key=KEYSECRET&code=CODESECRET&access_token=ATSECRET&Access-Token=D", "/k9?key=REDACTED&code=REDACTED&access_token=REDACTED&Access-Token=REDACTED")]
    [DataRow("/p?ACCESS_TOKEN=U&authToken=A&Access.Key=K&keyboard=1&codec=2", "/p?ACCESS_TOKEN=REDACTED&authToken=REDACTED&Access.Key=REDACTED&keyboard=1&codec=2")]
    [DataRow("/x?a=1;token=SECRET&b=2", "/x?a=1;token=REDACTED&b=2")]
    [DataRow("/x;token=SECRET", "/x;token=REDACTED")]
    [DataRow("/x?token=ab;cd?ef&b=2", "/x?token=REDACTED&b=2")]
    [DataRow("/x?a=1&amp;token=SECRET", "/x?a=1&amp;token=REDACTED")]
    [DataRow("/x?next=%2Fcb%3Fkey%3DSECRET&b=2", "/x?next=REDACTED&b=2")]
    [DataRow("/x?next=/cb?token=SECRET", "/x?next=/cb?token=REDACTED")]
    [DataRow("/x?token=", "/x?token=REDACTED")]
    [DataRow("http://h/p", "http://h/p")]
    [DataRow("http://h/p?", "http://h/p?")]
    [DataRow("/x?q=a%20b&next=%2Fcb%3Fpage%3D2&r=%3F", "/x?q=a%20b&next=%2Fcb%3Fpage%3D2&r=%3F")]
    public void Redacted_Reference_ReplacesOnlyCredentialValues(string reference, string expected)
    {
        Assert.AreEqual(expected, CredentialQueryRedactor.Redacted(reference));
    }

    [TestMethod]
    [DataRow("access%5Ftoken")]
    [DataRow("ap%69key")]
    [DataRow("private_token")]
    [DataRow("job_token")]
    [DataRow("oauth_token")]
    [DataRow("client_assertion")]
    [DataRow("code_verifier")]
    [DataRow("jwt")]
    [DataRow("bearer")]
    [DataRow("auth")]
    [DataRow("oauth")]
    [DataRow("passwd")]
    [DataRow("pwd")]
    [DataRow("pass")]
    [DataRow("passphrase")]
    [DataRow("user%5Bpassword%5D")]
    [DataRow("session")]
    [DataRow("JSESSIONID")]
    [DataRow("PHPSESSID")]
    [DataRow("secret_key")]
    [DataRow("subscription-key")]
    [DataRow("x-functions-key")]
    [DataRow("Ocp.Apim.Subscription.Key")]
    [DataRow("AWSAccessKeyId")]
    [DataRow("X-Amz-Signature")]
    [DataRow("X-Amz-Credential")]
    [DataRow("X-Amz-Security-Token")]
    [DataRow("sig")]
    [DataRow("api_sig")]
    [DataRow("authorization_code")]
    [DataRow("device_code")]
    [DataRow("id_token")]
    [DataRow("SAMLResponse")]
    [DataRow("ticket")]
    [DataRow("otp")]
    [DataRow("hmac")]
    public void Redacted_CredentialName_ReplacesItsValue(string name)
    {
        Assert.AreEqual($"/x?{name}=REDACTED&z=1", CredentialQueryRedactor.Redacted($"/x?{name}=SECRET&z=1"));
    }

    [TestMethod]
    [DataRow("author")]
    [DataRow("authority")]
    [DataRow("authorized")]
    [DataRow("keyword")]
    [DataRow("keyboard")]
    [DataRow("key_id")]
    [DataRow("codec")]
    [DataRow("country_code")]
    [DataRow("code_challenge")]
    [DataRow("compass")]
    [DataRow("design")]
    [DataRow("page_token")]
    [DataRow("nextPageToken")]
    [DataRow("NextToken")]
    [DataRow("continuation-token")]
    [DataRow("max_tokens")]
    [DataRow("token_type")]
    [DataRow("SignatureMethod")]
    [DataRow("SignatureVersion")]
    [DataRow("client_id")]
    [DataRow("state")]
    public void Redacted_OrdinaryName_KeepsItsValue(string name)
    {
        Assert.AreEqual($"/x?{name}=kept", CredentialQueryRedactor.Redacted($"/x?{name}=kept"));
    }

    [TestMethod]
    [DataRow("<http://h/a?token=SECRET>; rel=next", "<http://h/a?token=REDACTED>; rel=next")]
    [DataRow("5; url=http://h/a?key=SECRET then", "5; url=http://h/a?key=REDACTED then")]
    [DataRow("GET /chat?access_token=SECRET sent", "GET /chat?access_token=REDACTED sent")]
    [DataRow("failed; code = 5", "failed; code = 5")]
    [DataRow("a & b # c", "a & b # c")]
    public void RedactedInText_Text_EndsAValueWhereTheUrlEnds(string text, string expected)
    {
        Assert.AreEqual(expected, CredentialQueryRedactor.RedactedInText(text));
    }

    [TestMethod]
    [DataRow("password=ab#c;d?e", "password=REDACTED")]
    [DataRow("user=bob&Access%5FToken=SECRET&x=1", "user=bob&Access%5FToken=REDACTED&x=1")]
    [DataRow("next=%2Fcb%3Ftoken%3DSECRET&flag", "next=REDACTED&flag")]
    [DataRow("password&q=a?token=kept", "password&q=a?token=kept")]
    [DataRow("", "")]
    public void RedactedInForm_Body_ReplacesEachCredentialFieldsValueUpToTheNextAmpersand(string body, string expected)
    {
        Assert.AreEqual(expected, CredentialQueryRedactor.RedactedInForm(body));
    }

    [TestMethod]
    public void IsCredentialName_HeaderAndFieldNames_AreReadByWord()
    {
        Assert.IsTrue(CredentialQueryRedactor.IsCredentialName("Proxy-Authorization"));
        Assert.IsTrue(CredentialQueryRedactor.IsCredentialName("X-Api-Key"));
        Assert.IsFalse(CredentialQueryRedactor.IsCredentialName("Content-Type"));
    }
}
