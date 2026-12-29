namespace Curl.Networking;

/// <summary>Reads the settings Windows' own TLS follows, without changing any; the seam that lets a test give any policy.</summary>
internal interface IWindowsTlsSettingsReader
{
    /// <summary>Reads one registry value under <c>HKEY_LOCAL_MACHINE</c>.</summary>
    /// <param name="key">The key's path below <c>HKEY_LOCAL_MACHINE</c>.</param>
    /// <param name="name">The value's name.</param>
    /// <returns>The value as the registry holds it, or <see langword="null" /> when the key or the value does not exist.</returns>
    /// <exception cref="System.Security.SecurityException">This user may not read the key.</exception>
    /// <exception cref="UnauthorizedAccessException">This user may not read the key.</exception>
    /// <exception cref="IOException">The key is being deleted.</exception>
    object? Read(string key, string name);
}
