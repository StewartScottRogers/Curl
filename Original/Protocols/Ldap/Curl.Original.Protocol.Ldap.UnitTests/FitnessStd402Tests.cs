using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins fitness finding STD-402: the OpenLDAP dialect hands libldap the whole URL, so a
/// <c>#fragment</c> stays on the last part the URL has; the WinLDAP dialect ignores it.
/// </summary>
[TestClass]
public sealed class FitnessStd402Tests
{
    [TestMethod]
    public void OpenLdapRead_FragmentAfterTheScope_SpoilsTheScope()
    {
        LdapUrlReading reading = OpenLdapUrlReader.Read(CurlUrl.Parse("ldap://h/dc=example,dc=org??base#frag"));

        Assert.IsNull(reading.Search);
        Assert.AreEqual(CurlExitCode.UrlMalformat, reading.Failure!.ExitCode);
        Assert.AreEqual("LDAP local: bad or missing scope", reading.Failure.ErrorMessage);
    }

    [TestMethod]
    public void OpenLdapRead_FragmentWithNoQuery_StaysOnTheDn()
    {
        LdapSearchParameters search = OpenLdapUrlReader.Read(CurlUrl.Parse("ldap://h/dc=example,dc=org#frag")).Search!;

        Assert.AreEqual("dc=example,dc=org#frag", search.BaseObject);
        Assert.IsNull(search.Filter);
    }

    [TestMethod]
    public void OpenLdapRead_FragmentAfterTheFilter_StaysOnTheFilter()
    {
        LdapSearchParameters search = OpenLdapUrlReader.Read(CurlUrl.Parse("ldap://h/dc=example,dc=org?cn?sub?(uid=alice)#x")).Search!;

        Assert.AreEqual("dc=example,dc=org", search.BaseObject);
        Assert.AreEqual("(uid=alice)#x", search.Filter);
    }

    [TestMethod]
    public void WinLdapRead_Fragment_IsIgnored()
    {
        LdapSearchParameters noQuery = WinLdapUrlReader.Read(CurlUrl.Parse("ldap://h/dc=example,dc=org#frag")).Search!;
        LdapSearchParameters withFilter = WinLdapUrlReader.Read(CurlUrl.Parse("ldap://h/dc=example,dc=org?cn?sub?(uid=alice)#x")).Search!;
        LdapUrlReading withScope = WinLdapUrlReader.Read(CurlUrl.Parse("ldap://h/dc=example,dc=org??base#frag"));

        Assert.AreEqual("dc=example,dc=org", noQuery.BaseObject);
        Assert.AreEqual("(uid=alice)", withFilter.Filter);
        Assert.AreEqual(0, withScope.Search!.Scope);
    }
}
