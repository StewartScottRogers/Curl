using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Curl.Kerberos;

/// <summary>
/// Reads a <c>KEYRING:</c> credential cache from the Linux kernel keyring through an
/// <see cref="IKerberosKeyring" /> as MIT's <c>cc_keyring.c</c> does (BL-6550). The residual is
/// <c>anchor:collection:subsidiary</c>, <c>anchor:collection</c> or <c>collection</c> (anchor
/// <c>legacy</c>). The collection is the keyring <c>_krb_&lt;collection&gt;</c> in the anchor's
/// keyring (for <c>persistent</c>, <c>_krb</c> in the user's persistent keyring); without a
/// subsidiary the cache is the one its <c>krb_ccache:primary</c> key names, else the collection's
/// own name (<c>tkt</c> when that is empty). The cache keyring holds the default principal in
/// <c>__krb5_princ__</c>, the KDC time offset in <c>__krb5_time_offsets__</c>, and one key per
/// credential; principals and credentials are marshalled as in a version 4 <c>FILE:</c> cache.
/// </summary>
internal static class KeyringCredentialCacheReader
{
    private const string KeyringKeyType = "keyring";

    private const string UserKeyType = "user";

    private const string CollectionPrefix = "_krb_";

    private const string PersistentCollectionName = "_krb";

    private const string PrimaryKeyName = "krb_ccache:primary";

    private const string PrincipalKeyName = "__krb5_princ__";

    private const string TimeOffsetsKeyName = "__krb5_time_offsets__";

    private const string PersistentAnchor = "persistent";

    private const string LegacyAnchor = "legacy";

    private const string EmptyCollectionSubsidiary = "tkt";

    private const int CollectionVersion = 1;

    private const int PrimaryHeaderLength = 8;

    private const int TimeOffsetsLength = 8;

    /// <summary>Reads the cache <paramref name="residual" /> names.</summary>
    /// <param name="keyring">The kernel keyring.</param>
    /// <param name="residual">What follows <c>KEYRING:</c>, e.g. <c>session:r2k</c>.</param>
    /// <param name="readUserId">Gives the user id of a <c>persistent</c> anchor with an empty collection.</param>
    /// <exception cref="KerberosFileException">
    /// The anchor or a persistent anchor's user is not valid
    /// (<see cref="KerberosFileError.KeyringNameInvalid" />), the collection's primary key is
    /// malformed (<see cref="KerberosFileError.KeyringPrimaryMalformed" />), the cache or its
    /// principal is not there (<see cref="KerberosFileError.NotFound" />), or a credential is
    /// truncated.
    /// </exception>
    public static CredentialCache Read(IKerberosKeyring keyring, string residual, Func<uint> readUserId)
    {
        KeyringCacheName name = KeyringCacheName.Parse(residual);
        int? collection = FindCollection(keyring, name, readUserId);
        string subsidiary = name.Subsidiary ?? ReadPrimaryName(keyring, collection, name.Collection);
        int cache = FindCache(keyring, collection, name.Anchor, subsidiary) ?? throw new KerberosFileException(KerberosFileError.NotFound);
        int principalKey = keyring.Search(cache, UserKeyType, PrincipalKeyName) ?? throw new KerberosFileException(KerberosFileError.NotFound);
        byte[] principal = keyring.ReadPayload(principalKey) ?? throw new KerberosFileException(KerberosFileError.NotFound);
        int? timeOffsetsKey = keyring.Search(cache, UserKeyType, TimeOffsetsKeyName);
        TimeSpan? kdcTimeOffset = ReadTimeOffset(keyring, timeOffsetsKey);
        IReadOnlyList<int> members = keyring.ReadMembers(cache) ?? throw new KerberosFileException(KerberosFileError.NotFound);
        IEnumerable<int> credentialKeys = members.Where(key => key != principalKey && key != timeOffsetsKey);
        return new CredentialCache(kdcTimeOffset, CredentialCacheReader.ReadPrincipal(principal), ReadCredentials(keyring, credentialKeys));
    }

    private static int? FindCollection(IKerberosKeyring keyring, KeyringCacheName name, Func<uint> readUserId) =>
        name.Anchor == PersistentAnchor
            ? FindPersistentCollection(keyring, name.Collection, readUserId)
            : keyring.Search(AnchorKeyring(name.Anchor), KeyringKeyType, CollectionPrefix + name.Collection);

    private static int AnchorKeyring(string anchor) => anchor switch
    {
        "process" => IKerberosKeyring.ProcessKeyring,
        "thread" => IKerberosKeyring.ThreadKeyring,
        "session" or LegacyAnchor => IKerberosKeyring.SessionKeyring,
        "user" => IKerberosKeyring.UserKeyring,
        _ => throw new KerberosFileException(KerberosFileError.KeyringNameInvalid),
    };

    private static int? FindPersistentCollection(IKerberosKeyring keyring, string collection, Func<uint> readUserId)
    {
        uint userId = collection.Length == 0 ? readUserId() : ParseUserId(collection);
        int persistent = keyring.FindPersistentKeyring(userId) ?? throw new KerberosFileException(KerberosFileError.KeyringNameInvalid);
        return keyring.Search(persistent, KeyringKeyType, PersistentCollectionName);
    }

    private static uint ParseUserId(string collection) =>
        uint.TryParse(collection, NumberStyles.None, CultureInfo.InvariantCulture, out uint userId)
            ? userId
            : throw new KerberosFileException(KerberosFileError.KeyringNameInvalid);

    /// <summary>
    /// Gets the name the collection's primary key holds; with no key (or no collection), the name
    /// MIT would initialise it with: the collection's own name, or <c>tkt</c> when that is empty.
    /// </summary>
    private static string ReadPrimaryName(IKerberosKeyring keyring, int? collection, string collectionName)
    {
        int? primaryKey = collection is int id ? keyring.Search(id, UserKeyType, PrimaryKeyName) : null;
        if (primaryKey is not int key)
        {
            return collectionName.Length == 0 ? EmptyCollectionSubsidiary : collectionName;
        }

        return ParsePrimary(keyring.ReadPayload(key) ?? []);
    }

    private static string ParsePrimary(byte[] payload)
    {
        if (payload.Length < PrimaryHeaderLength)
        {
            throw new KerberosFileException(KerberosFileError.KeyringPrimaryMalformed);
        }

        int version = BinaryPrimitives.ReadInt32BigEndian(payload);
        uint length = BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(4));
        return version == CollectionVersion && length <= payload.Length - PrimaryHeaderLength
            ? Encoding.UTF8.GetString(payload, PrimaryHeaderLength, (int)length)
            : throw new KerberosFileException(KerberosFileError.KeyringPrimaryMalformed);
    }

    /// <summary>
    /// Finds the cache keyring in the collection; under the <c>legacy</c> anchor, also a cache an
    /// older MIT left in the session keyring, which MIT links into the collection when it first
    /// initialises it.
    /// </summary>
    private static int? FindCache(IKerberosKeyring keyring, int? collection, string anchor, string subsidiary)
    {
        int? cache = collection is int id ? keyring.Search(id, KeyringKeyType, subsidiary) : null;
        return cache ?? (anchor == LegacyAnchor ? keyring.Search(IKerberosKeyring.SessionKeyring, KeyringKeyType, subsidiary) : null);
    }

    private static TimeSpan? ReadTimeOffset(IKerberosKeyring keyring, int? timeOffsetsKey)
    {
        byte[]? payload = timeOffsetsKey is int key ? keyring.ReadPayload(key) : null;
        return payload is { Length: >= TimeOffsetsLength }
            ? TimeSpan.FromSeconds(BinaryPrimitives.ReadInt32BigEndian(payload)) + TimeSpan.FromMicroseconds(BinaryPrimitives.ReadInt32BigEndian(payload.AsSpan(4)))
            : null;
    }

    /// <summary>Reads each credential key; one gone since the keyring was listed is skipped, as MIT skips it.</summary>
    private static List<CachedCredential> ReadCredentials(IKerberosKeyring keyring, IEnumerable<int> credentialKeys)
    {
        List<CachedCredential> credentials = [];
        try
        {
            foreach (int key in credentialKeys)
            {
                byte[]? payload = keyring.ReadPayload(key);
                if (payload is not null)
                {
                    credentials.Add(ReadCredential(payload));
                }
            }
        }
        catch (KerberosFileException)
        {
            credentials.ForEach(credential => credential.SessionKey.Dispose());
            throw;
        }

        return credentials;
    }

    private static CachedCredential ReadCredential(byte[] payload)
    {
        try
        {
            return CredentialCacheReader.ReadCredential(payload);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
        }
    }

    /// <summary>A <c>KEYRING:</c> residual split as MIT's <c>parse_residual</c> splits it.</summary>
    private sealed record KeyringCacheName(string Anchor, string Collection, string? Subsidiary)
    {
        public static KeyringCacheName Parse(string residual)
        {
            int anchorEnd = residual.IndexOf(':', StringComparison.Ordinal);
            string anchor = anchorEnd < 0 ? LegacyAnchor : residual[..anchorEnd];
            string rest = residual[(anchorEnd + 1)..];
            int collectionEnd = rest.IndexOf(':', StringComparison.Ordinal);
            return collectionEnd < 0
                ? new KeyringCacheName(anchor, rest, null)
                : new KeyringCacheName(anchor, rest[..collectionEnd], rest[(collectionEnd + 1)..]);
        }
    }
}
