using System.Runtime.InteropServices;

namespace Curl.Authentication;

/// <summary>
/// Says whether the GSS-API library <c>NegotiateAuthentication</c> loads is there. Only Linux can lack it: Windows uses
/// SSPI and macOS ships GSS.framework. curl links it, so a curl that runs has it; Curl without it must not call the
/// runtime, which writes its own lines to stderr and fails with a type initializer error (BL-7526).
/// </summary>
public static class SystemGssApiLibrary
{
    /// <summary>The name the runtime loads MIT's library by.</summary>
    public const string LinuxLibraryName = "libgssapi_krb5.so.2";

    /// <summary>Gets whether the library can be loaded.</summary>
    /// <param name="isLinux">Whether the running system is Linux.</param>
    /// <param name="canLoad">Loads a library by name and says whether it did.</param>
    /// <returns><see langword="true" /> off Linux, else what <paramref name="canLoad" /> says.</returns>
    public static bool IsLoadable(bool isLinux, Func<string, bool> canLoad)
    {
        ArgumentNullException.ThrowIfNull(canLoad);
        return !isLinux || canLoad(LinuxLibraryName);
    }

    /// <summary>Loads the library named <paramref name="name" />, leaving it loaded, and says whether it did.</summary>
    /// <param name="name">The library's name.</param>
    /// <returns>Whether it loaded.</returns>
    public static bool TryLoad(string name) => NativeLibrary.TryLoad(name, out _);
}
