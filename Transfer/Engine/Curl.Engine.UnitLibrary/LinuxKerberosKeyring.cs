using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;
using Curl.Kerberos;

namespace Curl.Engine;

/// <summary>
/// The Linux kernel keyring a <c>KEYRING:</c> credential cache lives in, reached through the
/// <c>keyctl</c> system call as MIT's <c>cc_keyring.c</c> reaches it through libkeyutils
/// (BL-6550). libkeyutils is not always installed, so the call goes through libc's
/// <c>syscall</c> with the architecture's <c>keyctl</c> number. Off Linux, or on an architecture
/// whose number is not known here, there is no keyring: every search and read answers nothing.
/// </summary>
/// <remarks>
/// Every line needs the real kernel call, which Windows has not, so per ADR-0083 the type is left
/// out of the coverage measure; <c>KeyringCredentialCacheReader</c>, which holds the logic, is
/// covered through a fake keyring.
/// </remarks>
[ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin keyctl adapter, used on Linux only.")]
internal sealed partial class LinuxKerberosKeyring : IKerberosKeyring
{
    private const int KeyctlSearch = 10;

    private const int KeyctlRead = 11;

    private const int KeyctlGetPersistent = 22;

    private const int ReadAttempts = 3;

    private static readonly nint KeyctlNumber = OperatingSystem.IsLinux() ? KeyctlNumberOf(RuntimeInformation.ProcessArchitecture) : 0;

    /// <inheritdoc />
    public int? Search(int keyringId, string keyType, string description)
    {
        if (KeyctlNumber == 0)
        {
            return null;
        }

        nint key = SyscallSearch(KeyctlNumber, KeyctlSearch, keyringId, NullTerminated(keyType), NullTerminated(description), 0);
        return key < 0 ? null : (int)key;
    }

    /// <inheritdoc />
    public byte[]? ReadPayload(int keyId)
    {
        if (KeyctlNumber == 0)
        {
            return null;
        }

        for (int attempt = 0; attempt < ReadAttempts; attempt++)
        {
            nint size = SyscallRead(KeyctlNumber, KeyctlRead, keyId, [], 0);
            if (size < 0)
            {
                return null;
            }

            byte[] buffer = new byte[size];
            nint read = SyscallRead(KeyctlNumber, KeyctlRead, keyId, buffer, size);
            if (read < 0)
            {
                return null;
            }

            if (read <= size)
            {
                return buffer[..(int)read];
            }
        }

        return null;
    }

    /// <inheritdoc />
    public IReadOnlyList<int>? ReadMembers(int keyringId) =>
        ReadPayload(keyringId) is byte[] payload ? MemoryMarshal.Cast<byte, int>(payload).ToArray() : null;

    /// <inheritdoc />
    public int? FindPersistentKeyring(uint userId)
    {
        if (KeyctlNumber == 0)
        {
            return null;
        }

        nint keyring = SyscallGetPersistent(KeyctlNumber, KeyctlGetPersistent, (nint)userId, IKerberosKeyring.ProcessKeyring);
        if (keyring >= 0)
        {
            return (int)keyring;
        }

        return userId == GetEffectiveUserId() ? IKerberosKeyring.UserKeyring : null;
    }

    private static nint KeyctlNumberOf(Architecture architecture) => architecture switch
    {
        Architecture.X64 => 250,
        Architecture.Arm64 => 219,
        Architecture.X86 => 288,
        Architecture.Arm => 311,
        _ => 0,
    };

    private static byte[] NullTerminated(string text) => [.. Encoding.UTF8.GetBytes(text), 0];

    [LibraryImport("libc", EntryPoint = "syscall", SetLastError = true)]
    private static partial nint SyscallSearch(nint number, nint operation, nint keyring, byte[] type, byte[] description, nint destination);

    [LibraryImport("libc", EntryPoint = "syscall", SetLastError = true)]
    private static partial nint SyscallRead(nint number, nint operation, nint key, [Out] byte[] buffer, nint bufferLength);

    [LibraryImport("libc", EntryPoint = "syscall", SetLastError = true)]
    private static partial nint SyscallGetPersistent(nint number, nint operation, nint userId, nint destination);

    [LibraryImport("libc", EntryPoint = "geteuid")]
    private static partial uint GetEffectiveUserId();
}
