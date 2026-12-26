using System.Reflection;
using Curl.Extended.Protocol.Syslog.Client;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.UnitTests.Client;

[TestClass]
public sealed class SyslogExtensionTests
{
    [TestMethod]
    public void HookFor_NoOption_GivesNoHook()
    {
        Assert.IsNull(SyslogExtension.HookFor(ExtensionOptionValues.None));
    }

    [TestMethod]
    [DataRow("syslog://c/", true)]
    [DataRow("http://c/", false)]
    public async Task HookFor_TransportGiven_HandsItToSyslogTransfersAlone(string url, bool handed)
    {
        ITransferHook hook = SyslogExtension.HookFor(new ExtensionOptionValues(new Dictionary<string, string> { ["syslog-transport"] = "tcp" }))!;
        TransferContext context = new() { Url = CurlUrl.Parse(url), Output = new MemoryStream() };
        ITransferContext? seen = null;

        await hook.ExecuteAsync(context, next =>
        {
            seen = next;
            return ValueTask.FromResult(TransferResult.Success(0));
        });

        Assert.AreEqual(handed ? "tcp" : null, (seen as SyslogContext)?.Transport);
        Assert.AreEqual(!handed, ReferenceEquals(context, seen));
    }

    [TestMethod]
    public void SyslogContext_EveryMember_IsTheTransfersOwn()
    {
        TransferContext inner = new() { Url = CurlUrl.Parse("syslog://c/"), Output = new MemoryStream() };
        SyslogContext context = new(inner, "tcp");

        foreach (PropertyInfo property in typeof(ITransferContext).GetProperties())
        {
            Assert.AreEqual(property.GetValue(inner), property.GetValue(context), property.Name);
        }
    }
}
