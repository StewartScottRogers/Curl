using Curl.Extension.WebDavTools.Multistatus;
using Curl.Extension.WebDavTools.Sync;

namespace Curl.Extension.WebDavTools.UnitTests.Sync;

/// <summary>
/// Pins that the sync refuses, on every platform, the names Windows would map onto another file or open as a
/// device: a trailing dot or space, and the reserved device names with or without an extension (BL-6383, EXT-148).
/// </summary>
[TestClass]
public sealed class WebDavSyncWindowsNameRefusalTests
{
    private static readonly DateTimeOffset Modified = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    [DataRow("/c/x.txt.")]
    [DataRow("/c/y.txt ")]
    [DataRow("/c/dir./")]
    [DataRow("/c/dir /")]
    [DataRow("/c/...")]
    public void Plan_NameEndingInADotOrASpace_IsRefusedAsAnInvalidFileName(string href)
    {
        var plan = Plan("/c/", href);

        Assert.AreEqual(new WebDavSyncRefusal(href, WebDavSyncRefusalKind.InvalidFileName), plan.Refusals.Single());
        Assert.IsEmpty(plan.Downloads);
        Assert.IsEmpty(plan.SubCollections);
    }

    [TestMethod]
    [DataRow("/d/CON")]
    [DataRow("/d/con")]
    [DataRow("/d/Prn")]
    [DataRow("/d/AUX")]
    [DataRow("/d/aux.txt")]
    [DataRow("/d/nul.tar.gz")]
    [DataRow("/d/COM0")]
    [DataRow("/d/COM1")]
    [DataRow("/d/com9.log")]
    [DataRow("/d/LPT0")]
    [DataRow("/d/lpt5.txt")]
    [DataRow("/d/COM¹")]
    [DataRow("/d/LPT².txt")]
    [DataRow("/d/COM³")]
    [DataRow("/d/CON /")]
    public void Plan_ReservedDeviceName_IsRefusedAsAnInvalidFileName(string href)
    {
        var plan = Plan("/d/", href);

        Assert.AreEqual(new WebDavSyncRefusal(href, WebDavSyncRefusalKind.InvalidFileName), plan.Refusals.Single());
        Assert.IsEmpty(plan.Downloads);
    }

    [TestMethod]
    [DataRow("/d/x.txt")]
    [DataRow("/d/console.txt")]
    [DataRow("/d/auxiliary")]
    [DataRow("/d/COM")]
    [DataRow("/d/COM10")]
    [DataRow("/d/COMA")]
    [DataRow("/d/LPT")]
    [DataRow("/d/lpt12.txt")]
    [DataRow("/d/.con")]
    [DataRow("/d/a.con")]
    [DataRow("/d/nulx")]
    public void Plan_NameThatOnlyLooksLikeADevice_IsDownloaded(string href)
    {
        var plan = Plan("/d/", href);

        Assert.IsEmpty(plan.Refusals);
        Assert.AreEqual(href, plan.Downloads.Single().Href);
    }

    private static WebDavSyncPlan Plan(string collection, string href) =>
        new WebDavSyncPlanner(new NoLocalFiles()).Plan(collection, [new WebDavResourceEntry(href, href.EndsWith('/'), href.EndsWith('/') ? null : 1, Modified, "\"e\"", 200)], "local");

    private sealed class NoLocalFiles : IWebDavLocalFileSystem
    {
        public bool NamesIgnoreCase => true;

        public WebDavLocalFile? FindFile(string path) => null;
    }
}
