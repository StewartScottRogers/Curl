namespace Curl.Networking.Fakes;

/// <summary>A registry of the test's own: the values set in it, and nothing else. An <see cref="Exception" /> as a value is thrown.</summary>
internal sealed class FakeWindowsTlsSettingsReader : IWindowsTlsSettingsReader
{
    private readonly Dictionary<string, object> _values = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Sets a value.</summary>
    /// <param name="key">The key's path below <c>HKEY_LOCAL_MACHINE</c>.</param>
    /// <param name="name">The value's name.</param>
    /// <param name="value">What <see cref="Read" /> gives, or throws.</param>
    /// <returns>This reader.</returns>
    public FakeWindowsTlsSettingsReader With(string key, string name, object value)
    {
        _values[$@"{key}\{name}"] = value;
        return this;
    }

    /// <inheritdoc />
    public object? Read(string key, string name) =>
        _values.GetValueOrDefault($@"{key}\{name}") is Exception refused ? throw refused : _values.GetValueOrDefault($@"{key}\{name}");
}
