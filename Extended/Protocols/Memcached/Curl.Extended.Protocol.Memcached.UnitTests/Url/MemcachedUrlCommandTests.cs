using System.Text;

namespace Curl.Extended.Protocol.Memcached.Url;

[TestClass]
public sealed class MemcachedUrlCommandTests
{
    [TestMethod]
    [DataRow("/get/greeting", null, "get", "greeting", 0UL, 0L, 0U)]
    [DataRow("/gat/greeting", "exptime=60", "gat", "greeting", 0UL, 60L, 0U)]
    [DataRow("/set/caf%C3%A9", "flags=7&exptime=60", "set", "café", 0UL, 60L, 7U)]
    [DataRow("/add/a+b", "&flags=4294967295&", "add", "a+b", 0UL, 0L, 4294967295U)]
    [DataRow("/replace/a%2Fb", "exptime=2592001", "replace", "a/b", 0UL, 2592001L, 0U)]
    [DataRow("/append/k", "", "append", "k", 0UL, 0L, 0U)]
    [DataRow("/prepend/k", null, "prepend", "k", 0UL, 0L, 0U)]
    [DataRow("/delete/k", null, "delete", "k", 0UL, 0L, 0U)]
    [DataRow("/incr/k/18446744073709551615", null, "incr", "k", 18446744073709551615UL, 0L, 0U)]
    [DataRow("/decr/k/0", null, "decr", "k", 0UL, 0L, 0U)]
    [DataRow("/touch/k", "exptime=%2D1", "touch", "k", 0UL, -1L, 0U)]
    [DataRow("/set/k", "exptime=2147483647", "set", "k", 0UL, 2147483647L, 0U)]
    [DataRow("/touch/k", "exptime=-2147483648", "touch", "k", 0UL, -2147483648L, 0U)]
    [DataRow("/flush_all", null, "flush_all", "", 0UL, 0L, 0U)]
    [DataRow("/version", null, "version", "", 0UL, 0L, 0U)]
    [DataRow("/st%61ts", null, "stats", "", 0UL, 0L, 0U)]
    public void Parse_reads_the_command_its_key_and_its_options(string path, string? query, string name, string key, ulong amount, long expTime, uint flags)
    {
        MemcachedUrlCommand? command = MemcachedUrlCommand.Parse(path, query, out string refusal);

        Assert.AreEqual(string.Empty, refusal);

        Assert.IsNotNull(command);
        Assert.AreEqual(
            (name, key, amount, expTime, flags),
            (command.Shape.Name, Encoding.UTF8.GetString(command.Key), command.Amount, command.ExpTime, command.Flags));
    }

    [TestMethod]
    [DataRow("/", null)]
    [DataRow("", null)]
    [DataRow("/fetch/greeting", null)]
    [DataRow("/GET/greeting", null)]
    [DataRow("/get", null)]
    [DataRow("/get/", null)]
    [DataRow("/set/", null)]
    [DataRow("/get/a/b", null)]
    [DataRow("/get/a/", null)]
    [DataRow("/incr/k", null)]
    [DataRow("/version/x", null)]
    [DataRow("/get/two%20words", null)]
    [DataRow("/get/a%09b", null)]
    [DataRow("/get/a%00", null)]
    [DataRow("/get/a%0D%0Aflush_all", null)]
    [DataRow("/get/a%7F", null)]
    [DataRow("/incr/k/-1", null)]
    [DataRow("/incr/k/18446744073709551616", null)]
    [DataRow("/decr/k/x", null)]
    [DataRow("/decr/k/", null)]
    [DataRow("/get/greeting", "colour=red")]
    [DataRow("/get/greeting", "exptime=1")]
    [DataRow("/delete/k", "flags=1")]
    [DataRow("/append/k", "flags=1")]
    [DataRow("/prepend/k", "exptime=1")]
    [DataRow("/touch/k", "flags=1&exptime=1")]
    [DataRow("/touch/k", null)]
    [DataRow("/gat/k", "")]
    [DataRow("/set/k", "exptime=1&exptime=1")]
    [DataRow("/set/k", "flags=1&flags=2")]
    [DataRow("/set/k", "flags=4294967296")]
    [DataRow("/set/k", "flags=-1")]
    [DataRow("/set/k", "flags=")]
    [DataRow("/set/k", "flags")]
    [DataRow("/set/k", "exptime=+1")]
    [DataRow("/set/k", "exptime=1.5")]
    [DataRow("/set/k", "exptime=2147483648")]
    [DataRow("/add/k", "exptime=2147483648")]
    [DataRow("/replace/k", "exptime=-2147483649")]
    [DataRow("/gat/k", "exptime=4294967296")]
    [DataRow("/touch/k", "exptime=-2147483649")]
    public void Parse_refuses_a_malformed_URL(string path, string? query)
    {
        Assert.IsNull(MemcachedUrlCommand.Parse(path, query, out string refusal));
        Assert.AreNotEqual(string.Empty, refusal);
    }

    [TestMethod]
    public void Parse_takes_a_key_of_250_bytes_and_refuses_one_of_251()
    {
        Assert.IsNotNull(MemcachedUrlCommand.Parse("/get/" + new string('k', 250), null, out _));
        Assert.IsNull(MemcachedUrlCommand.Parse("/get/" + new string('k', 251), null, out _));
    }

    private const string BadKey = "The memcached key in the URL is not 1 to 250 bytes without spaces or control characters";

    [TestMethod]
    [DataRow("/", null, "No memcached command found in the URL")]
    [DataRow("/fetch/k", "nosuch=1", "No memcached command found in the URL")]
    [DataRow("/get", null, "No memcached command found in the URL")]
    [DataRow("/get/", null, BadKey)]
    [DataRow("/set/a%0d%0adelete%20k", null, BadKey)]
    [DataRow("/incr/two%20words/x", null, BadKey)]
    [DataRow("/incr/k/x", null, "The number for the memcached command incr is not a whole number from 0 to 18446744073709551615")]
    [DataRow("/set/k", "nosuch=1", "The memcached command set takes no query key 'nosuch'")]
    [DataRow("/get/k", "flags=abc", "The memcached command get takes no query key 'flags'")]
    [DataRow("/delete/k", "exptime=1", "The memcached command delete takes no query key 'exptime'")]
    [DataRow("/set/k", "exptime=1&exptime=1", "The memcached query key exptime is given twice")]
    [DataRow("/set/k", "flags=1&flags=2", "The memcached query key flags is given twice")]
    [DataRow("/set/k", "exptime=99999999999", "The value of the memcached query key exptime is not a whole number from -2147483648 to 2147483647")]
    [DataRow("/set/k", "flags=abc", "The value of the memcached query key flags is not a whole number from 0 to 4294967295")]
    [DataRow("/touch/k", null, "The memcached command touch needs the query key exptime")]
    public void Parse_names_what_is_wrong_with_the_URL(string path, string? query, string expected)
    {
        MemcachedUrlCommand.Parse(path, query, out string refusal);

        Assert.AreEqual(expected, refusal);
    }
}
