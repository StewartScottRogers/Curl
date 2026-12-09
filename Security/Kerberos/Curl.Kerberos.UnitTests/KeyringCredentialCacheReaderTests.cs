using System.Buffers.Binary;
using System.Text;

namespace Curl.Kerberos;

/// <summary>
/// Checks that a <c>KEYRING:</c> cache is read from an in-memory kernel keyring laid out as MIT's
/// <c>cc_keyring.c</c> lays it out (BL-6550), through <see cref="CredentialCacheStore" />, with the
/// principal and credential bytes cut from the cache MIT's <c>kinit</c> wrote
/// (<see cref="RecordedKerberosFiles" />): that version 4 cache holds its default principal from
/// offset 16 to 49 and its ticket-granting ticket from offset 227 to 797.
/// </summary>
[TestClass]
public sealed class KeyringCredentialCacheReaderTests
{
    private static readonly byte[] AlicePrincipal = RecordedKerberosFiles.AliceCredentialCache[16..49];

    private static readonly byte[] TicketGrantingTicket = RecordedKerberosFiles.AliceCredentialCache[227..797];

    [TestMethod]
    public void Read_SessionCollectionWithoutPrimaryKey_ReadsTheCacheNamedForTheCollection()
    {
        FakeKeyring keyring = new();
        int collection = keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_r2k");
        AddCache(keyring, collection, "r2k");

        using CredentialCache read = Store(keyring).Read("KEYRING:session:r2k");

        Assert.AreEqual("alice@EXAMPLE.TEST", read.DefaultPrincipal.ToString());
        Assert.IsNull(read.KdcTimeOffset);
        Assert.AreEqual("krbtgt/EXAMPLE.TEST@EXAMPLE.TEST", read.Credentials.Single().Server.ToString());
    }

    [TestMethod]
    public void ReadDefault_Krb5ccnameNamesAKeyringCache_ReadsIt()
    {
        FakeKeyring keyring = new();
        AddCache(keyring, keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_r2k"), "r2k");
        CredentialCacheStore store = new(new InMemoryKerberosFiles(), name => name == CredentialCacheStore.CacheNameVariable ? "KEYRING:session:r2k" : null, () => 1000, keyring: keyring);

        using CredentialCache read = store.ReadDefault();

        Assert.AreEqual("alice@EXAMPLE.TEST", read.DefaultPrincipal.ToString());
    }

    [TestMethod]
    public void Read_PrimaryKeyNamesACache_ReadsThatCacheAndItsTimeOffsets()
    {
        FakeKeyring keyring = new();
        int collection = keyring.AddKeyring(IKerberosKeyring.UserKeyring, "_krb_alice");
        keyring.AddUserKey(collection, "krb_ccache:primary", Primary(1, "krb_ccache_X"));
        AddCache(keyring, collection, "alice");
        int cache = AddCache(keyring, collection, "krb_ccache_X");
        keyring.AddUserKey(cache, "__krb5_time_offsets__", [0, 0, 0, 5, 0, 0, 0, 250]);

        using CredentialCache read = Store(keyring).Read("KEYRING:user:alice");

        Assert.AreEqual(TimeSpan.FromSeconds(5) + TimeSpan.FromMicroseconds(250), read.KdcTimeOffset);
        Assert.HasCount(1, read.Credentials, "The principal and time offset keys are not credentials.");
    }

    [TestMethod]
    [DataRow("process", IKerberosKeyring.ProcessKeyring)]
    [DataRow("thread", IKerberosKeyring.ThreadKeyring)]
    [DataRow("session", IKerberosKeyring.SessionKeyring)]
    [DataRow("user", IKerberosKeyring.UserKeyring)]
    public void Read_SubsidiaryNamed_SearchesTheAnchorsCollectionForIt(string anchor, int anchorKeyring)
    {
        FakeKeyring keyring = new();
        AddCache(keyring, keyring.AddKeyring(anchorKeyring, "_krb_c"), "tkt7");

        using CredentialCache read = Store(keyring).Read($"KEYRING:{anchor}:c:tkt7");

        Assert.HasCount(1, read.Credentials);
    }

    [TestMethod]
    public void Read_EmptyCollectionName_ReadsTheCacheNamedTkt()
    {
        FakeKeyring keyring = new();
        AddCache(keyring, keyring.AddKeyring(IKerberosKeyring.ProcessKeyring, "_krb_"), "tkt");

        using CredentialCache read = Store(keyring).Read("KEYRING:process:");

        Assert.HasCount(1, read.Credentials);
    }

    [TestMethod]
    public void Read_LegacyNameWithACacheLeftInTheSessionKeyring_ReadsThatCache()
    {
        FakeKeyring keyring = new();
        AddCache(keyring, IKerberosKeyring.SessionKeyring, "old");

        using CredentialCache read = Store(keyring).Read("KEYRING:old");

        Assert.HasCount(1, read.Credentials);
    }

    [TestMethod]
    public void Read_LegacyCollectionHoldingTheCache_ReadsIt()
    {
        FakeKeyring keyring = new();
        AddCache(keyring, keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_new"), "new");

        using CredentialCache read = Store(keyring).Read("KEYRING:legacy:new");

        Assert.HasCount(1, read.Credentials);
    }

    [TestMethod]
    public void Read_PersistentAnchorWithEmptyCollection_ReadsTheEffectiveUsersPersistentKeyring()
    {
        FakeKeyring keyring = new();
        int persistent = keyring.AddKeyring(IKerberosKeyring.UserKeyring, "_persistent.1000");
        keyring.PersistentKeyrings[1000] = persistent;
        AddCache(keyring, keyring.AddKeyring(persistent, "_krb"), "tkt");

        using CredentialCache read = Store(keyring).Read("KEYRING:persistent:");

        Assert.HasCount(1, read.Credentials);
    }

    [TestMethod]
    public void Read_PersistentAnchorWithUserId_ReadsThatUsersPersistentKeyring()
    {
        FakeKeyring keyring = new();
        int persistent = keyring.AddKeyring(IKerberosKeyring.UserKeyring, "_persistent.42");
        keyring.PersistentKeyrings[42] = persistent;
        AddCache(keyring, keyring.AddKeyring(persistent, "_krb"), "c");

        using CredentialCache read = Store(keyring).Read("KEYRING:persistent:42:c");

        Assert.HasCount(1, read.Credentials);
    }

    [TestMethod]
    [DataRow("KEYRING:nowhere:c")]
    [DataRow("KEYRING:persistent:alice")]
    [DataRow("KEYRING:persistent:7")]
    public void Read_AnchorOrPersistentUserNotValid_FailsAsKeyringNameInvalid(string cacheName)
    {
        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(new FakeKeyring()).Read(cacheName));

        Assert.AreEqual(KerberosFileError.KeyringNameInvalid, failure.Error);
    }

    [TestMethod]
    [DataRow(new byte[] { 0, 0, 0, 1, 0, 0, 0 })]
    [DataRow(new byte[] { 0, 0, 0, 2, 0, 0, 0, 1, (byte)'c' })]
    [DataRow(new byte[] { 0, 0, 0, 1, 0, 0, 0, 2, (byte)'c' })]
    public void Read_PrimaryKeyMalformed_FailsAsKeyringPrimaryMalformed(byte[] payload)
    {
        FakeKeyring keyring = new();
        keyring.AddUserKey(keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_c"), "krb_ccache:primary", payload);

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(keyring).Read("KEYRING:session:c"));

        Assert.AreEqual(KerberosFileError.KeyringPrimaryMalformed, failure.Error);
    }

    [TestMethod]
    public void Read_PrimaryKeyUnreadable_FailsAsKeyringPrimaryMalformed()
    {
        FakeKeyring keyring = new();
        keyring.AddUserKey(keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_c"), "krb_ccache:primary", null);

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(keyring).Read("KEYRING:session:c"));

        Assert.AreEqual(KerberosFileError.KeyringPrimaryMalformed, failure.Error);
    }

    [TestMethod]
    [DataRow("KEYRING:session:c")]
    [DataRow("KEYRING:session:c:other")]
    [DataRow("KEYRING:legacy:c")]
    public void Read_NoCacheKeyring_FailsAsNotFound(string cacheName)
    {
        FakeKeyring keyring = new();
        keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_c");

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(keyring).Read(cacheName));

        Assert.AreEqual(KerberosFileError.NotFound, failure.Error);
    }

    [TestMethod]
    public void Read_NoPrincipalKey_FailsAsNotFound()
    {
        FakeKeyring keyring = new();
        keyring.AddKeyring(keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_c"), "c");

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(keyring).Read("KEYRING:session:c"));

        Assert.AreEqual(KerberosFileError.NotFound, failure.Error);
    }

    [TestMethod]
    public void Read_PrincipalKeyUnreadable_FailsAsNotFound()
    {
        FakeKeyring keyring = new();
        int cache = keyring.AddKeyring(keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_c"), "c");
        keyring.AddUserKey(cache, "__krb5_princ__", null);

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(keyring).Read("KEYRING:session:c"));

        Assert.AreEqual(KerberosFileError.NotFound, failure.Error);
    }

    [TestMethod]
    public void Read_CacheKeyringMembersUnreadable_FailsAsNotFound()
    {
        FakeKeyring keyring = new();
        int cache = AddCache(keyring, keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_c"), "c");
        keyring.UnreadableKeyring = cache;

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(keyring).Read("KEYRING:session:c"));

        Assert.AreEqual(KerberosFileError.NotFound, failure.Error);
    }

    [TestMethod]
    public void Read_TimeOffsetsShorterThanEightBytes_HasNoTimeOffset()
    {
        FakeKeyring keyring = new();
        int cache = AddCache(keyring, keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_c"), "c");
        keyring.AddUserKey(cache, "__krb5_time_offsets__", [0, 0, 0, 5]);

        using CredentialCache read = Store(keyring).Read("KEYRING:session:c");

        Assert.IsNull(read.KdcTimeOffset);
        Assert.HasCount(1, read.Credentials);
    }

    [TestMethod]
    public void Read_CredentialKeyGoneSinceListing_SkipsIt()
    {
        FakeKeyring keyring = new();
        int cache = AddCache(keyring, keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_c"), "c");
        keyring.Unlink(keyring.AddUserKey(cache, "gone", TicketGrantingTicket));

        using CredentialCache read = Store(keyring).Read("KEYRING:session:c");

        Assert.HasCount(1, read.Credentials);
    }

    [TestMethod]
    public void Read_SecondCredentialTruncated_FailsAsTruncated()
    {
        FakeKeyring keyring = new();
        int cache = AddCache(keyring, keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_c"), "c");
        keyring.AddUserKey(cache, "cut", TicketGrantingTicket[..40]);

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(keyring).Read("KEYRING:session:c"));

        Assert.AreEqual(KerberosFileError.Truncated, failure.Error);
    }

    [TestMethod]
    public void Read_NoKeyringGiven_FailsAsUnsupportedType()
    {
        CredentialCacheStore store = new(new InMemoryKerberosFiles(), _ => null, () => 1000);

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => store.Read("KEYRING:session:c"));

        Assert.AreEqual(KerberosFileError.UnsupportedType, failure.Error);
    }

    /// <summary>Adds a cache keyring holding Alice's principal and her ticket-granting ticket, as <c>kinit</c> leaves it.</summary>
    internal static int AddCache(FakeKeyring keyring, int collection, string name)
    {
        int cache = keyring.AddKeyring(collection, name);
        keyring.AddUserKey(cache, "__krb5_princ__", AlicePrincipal);
        keyring.AddUserKey(cache, "krbtgt/EXAMPLE.TEST@EXAMPLE.TEST", TicketGrantingTicket);
        return cache;
    }

    private static byte[] Primary(int version, string name)
    {
        byte[] payload = new byte[8 + name.Length];
        BinaryPrimitives.WriteInt32BigEndian(payload, version);
        BinaryPrimitives.WriteInt32BigEndian(payload.AsSpan(4), name.Length);
        Encoding.UTF8.GetBytes(name).CopyTo(payload, 8);
        return payload;
    }

    private static CredentialCacheStore Store(FakeKeyring keyring) => new(new InMemoryKerberosFiles(), _ => null, () => 1000, keyring: keyring);
}
