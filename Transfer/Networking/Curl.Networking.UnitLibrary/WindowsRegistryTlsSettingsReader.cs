using System.Runtime.Versioning;

using Microsoft.Win32;

namespace Curl.Networking;

/// <summary>The <see cref="IWindowsTlsSettingsReader" /> of the computer curl runs on: its registry, opened read-only.</summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsRegistryTlsSettingsReader : IWindowsTlsSettingsReader
{
    /// <inheritdoc />
    public object? Read(string key, string name) => Registry.GetValue($@"HKEY_LOCAL_MACHINE\{key}", name, null);
}
