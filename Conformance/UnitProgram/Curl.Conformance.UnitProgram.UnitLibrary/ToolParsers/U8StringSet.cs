namespace Curl.Conformance.UnitProgram.ToolParsers;

/// <summary>
/// The C# counterpart of curl 8.23.0's <c>lib/u8_strset.c</c>, the set of strings identified by a byte that
/// <c>unit3211</c> checks: setting an id replaces its string, setting a null string unsets the id, and getting
/// an id that is not there gives null. Curl has no such type, so the port keeps it beside the program that
/// checks it; the C program's Robin Hood hash table is a dictionary here, as nothing the program reads can tell.
/// </summary>
public sealed class U8StringSet
{
    private readonly Dictionary<byte, string> strings = [];

    /// <summary>How many ids have a string, <c>Curl_u8_strset_count</c>.</summary>
    public int Count => strings.Count;

    /// <summary>The string of <paramref name="id"/>, <c>Curl_u8_strset_get</c>.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The string, or <see langword="null"/> when the id is not in the set.</returns>
    public string? Get(byte id) => strings.GetValueOrDefault(id);

    /// <summary>Sets the string of <paramref name="id"/>, replacing one, or unsets it for a null string, <c>u8_strset_set</c>.</summary>
    /// <param name="id">The id.</param>
    /// <param name="value">The string, or <see langword="null"/> to unset the id.</param>
    public void Set(byte id, string? value)
    {
        if (value is null)
        {
            Unset(id);
            return;
        }

        strings[id] = value;
    }

    /// <summary>Removes <paramref name="id"/> and its string when they are there, <c>Curl_u8_strset_unset</c>.</summary>
    /// <param name="id">The id.</param>
    public void Unset(byte id) => strings.Remove(id);

    /// <summary>Removes every id, <c>Curl_u8_strset_clear</c>.</summary>
    public void Clear() => strings.Clear();
}
