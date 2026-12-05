namespace Curl.Conformance.UnitProgram.ToolParsers;

/// <summary>
/// The C# counterpart of curl 8.23.0's <c>lib/u32_ptrset.c</c>, the set of objects identified by a 32-bit
/// number that <c>unit3211</c> checks: setting an id replaces its object, setting a null object unsets the id,
/// and getting an id that is not there gives null. Curl has no such type, so the port keeps it beside the
/// program that checks it; the C program's hash table is a dictionary here, and its destructor and visit
/// callbacks, which the program does not use, are left out.
/// </summary>
public sealed class U32PointerSet
{
    private readonly Dictionary<uint, object> objects = [];

    /// <summary>How many ids have an object, <c>Curl_u32_ptrset_count</c>.</summary>
    public int Count => objects.Count;

    /// <summary>The object of <paramref name="id"/>, <c>Curl_u32_ptrset_get</c>.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The object, or <see langword="null"/> when the id is not in the set.</returns>
    public object? Get(uint id) => objects.GetValueOrDefault(id);

    /// <summary>Sets the object of <paramref name="id"/>, replacing one, or unsets it for a null object, <c>Curl_u32_ptrset_set</c>.</summary>
    /// <param name="id">The id.</param>
    /// <param name="value">The object, or <see langword="null"/> to unset the id.</param>
    public void Set(uint id, object? value)
    {
        if (value is null)
        {
            Unset(id);
            return;
        }

        objects[id] = value;
    }

    /// <summary>Removes <paramref name="id"/> and its object when they are there, <c>Curl_u32_ptrset_unset</c>.</summary>
    /// <param name="id">The id.</param>
    public void Unset(uint id) => objects.Remove(id);

    /// <summary>Removes every id, <c>Curl_u32_ptrset_clear</c>.</summary>
    public void Clear() => objects.Clear();
}
