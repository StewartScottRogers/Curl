namespace Curl.Kerberos;

/// <summary>
/// The Linux kernel key retention service as MIT's <c>cc_keyring.c</c> uses it to hold a
/// <c>KEYRING:</c> credential cache: search a keyring for a key, read a key's payload, list a
/// keyring's members and find a user's persistent keyring. It is injected so this library makes
/// no system call and its tests need no kernel keyring; the <c>keyctl</c> implementation lives in
/// <c>Curl.Engine.UnitLibrary</c> (BL-6550).
/// </summary>
public interface IKerberosKeyring
{
    /// <summary>The kernel's <c>KEY_SPEC_THREAD_KEYRING</c>, the calling thread's keyring.</summary>
    public const int ThreadKeyring = -1;

    /// <summary>The kernel's <c>KEY_SPEC_PROCESS_KEYRING</c>, the calling process's keyring.</summary>
    public const int ProcessKeyring = -2;

    /// <summary>The kernel's <c>KEY_SPEC_SESSION_KEYRING</c>, the calling process's session keyring.</summary>
    public const int SessionKeyring = -3;

    /// <summary>The kernel's <c>KEY_SPEC_USER_KEYRING</c>, the calling user's keyring.</summary>
    public const int UserKeyring = -4;

    /// <summary>
    /// Searches <paramref name="keyringId" /> and the keyrings it links, as
    /// <c>keyctl_search(keyringId, keyType, description, 0)</c> does.
    /// </summary>
    /// <param name="keyringId">The keyring searched: a key serial number or one of the special ids above.</param>
    /// <param name="keyType">The key's type, <c>keyring</c> or <c>user</c>.</param>
    /// <param name="description">The key's description, its name.</param>
    /// <returns>The key's serial number, or <see langword="null" /> when no such key can be found.</returns>
    int? Search(int keyringId, string keyType, string description);

    /// <summary>Reads a key's payload, as <c>keyctl_read_alloc</c> does.</summary>
    /// <param name="keyId">The key's serial number.</param>
    /// <returns>The payload, or <see langword="null" /> when the key is gone, expired or not readable.</returns>
    byte[]? ReadPayload(int keyId);

    /// <summary>Lists the keys a keyring links, as <c>keyctl_read_alloc</c> on a keyring does.</summary>
    /// <param name="keyringId">The keyring's serial number.</param>
    /// <returns>The serial numbers of its members, or <see langword="null" /> when it cannot be read.</returns>
    IReadOnlyList<int>? ReadMembers(int keyringId);

    /// <summary>
    /// Finds <paramref name="userId" />'s persistent keyring as MIT's <c>GET_PERSISTENT</c> does:
    /// <c>keyctl_get_persistent</c>, else the user keyring when the kernel has no persistent
    /// keyrings and <paramref name="userId" /> is the effective user.
    /// </summary>
    /// <param name="userId">The user's numeric id.</param>
    /// <returns>The keyring's serial number, or <see langword="null" /> when there is none.</returns>
    int? FindPersistentKeyring(uint userId);
}
