namespace Curl.Kerberos;

/// <summary>
/// An in-memory Linux kernel keyring: keyrings and user keys with serial numbers from 100 up,
/// the special session, process, thread and user keyrings as four empty keyrings, and a search
/// that looks through linked keyrings as <c>keyctl_search</c> does, so no test needs a kernel
/// keyring. It keeps the ids searched and read.
/// </summary>
internal sealed class FakeKeyring : IKerberosKeyring
{
    private const string KeyringKeyType = "keyring";

    private readonly Dictionary<int, Key> keys = [];

    private int nextId = 100;

    public FakeKeyring()
    {
        foreach (int special in new[] { IKerberosKeyring.ThreadKeyring, IKerberosKeyring.ProcessKeyring, IKerberosKeyring.SessionKeyring, IKerberosKeyring.UserKeyring })
        {
            keys[special] = new Key(KeyringKeyType, "special", null);
        }
    }

    /// <summary>Gets or sets the persistent keyring <see cref="FindPersistentKeyring" /> gives for each user id.</summary>
    public Dictionary<uint, int> PersistentKeyrings { get; } = [];

    /// <summary>Gets the keys whose payload was asked for, in order.</summary>
    public List<int> PayloadsRead { get; } = [];

    /// <summary>Gets or sets a keyring whose member list cannot be read.</summary>
    public int? UnreadableKeyring { get; set; }

    /// <summary>Adds a keyring named <paramref name="name" /> to <paramref name="parent" />.</summary>
    public int AddKeyring(int parent, string name) => Add(parent, new Key(KeyringKeyType, name, null));

    /// <summary>Adds a user key named <paramref name="name" /> holding <paramref name="payload" /> to <paramref name="keyring" />.</summary>
    public int AddUserKey(int keyring, string name, byte[]? payload) => Add(keyring, new Key("user", name, payload));

    /// <summary>Makes a key's payload unreadable while it stays linked, as a key unlinked or expired since the keyring was listed.</summary>
    public void Unlink(int key) => keys[key] = keys[key] with { Payload = null };

    public int? Search(int keyringId, string keyType, string description)
    {
        foreach (int member in keys[keyringId].Members)
        {
            Key key = keys[member];
            if (key.Type == keyType && key.Description == description)
            {
                return member;
            }

            if (key.Type == KeyringKeyType && Search(member, keyType, description) is int nested)
            {
                return nested;
            }
        }

        return null;
    }

    public byte[]? ReadPayload(int keyId)
    {
        PayloadsRead.Add(keyId);
        return keys[keyId].Payload is byte[] payload ? [.. payload] : null;
    }

    public IReadOnlyList<int>? ReadMembers(int keyringId) => keyringId == UnreadableKeyring ? null : [.. keys[keyringId].Members];

    public int? FindPersistentKeyring(uint userId) => PersistentKeyrings.TryGetValue(userId, out int keyring) ? keyring : null;

    private int Add(int parent, Key key)
    {
        int id = nextId++;
        keys[id] = key;
        keys[parent].Members.Add(id);
        return id;
    }

    private sealed record Key(string Type, string Description, byte[]? Payload)
    {
        public List<int> Members { get; } = [];
    }
}
