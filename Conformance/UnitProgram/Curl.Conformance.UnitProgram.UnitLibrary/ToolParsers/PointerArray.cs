namespace Curl.Conformance.UnitProgram.ToolParsers;

/// <summary>
/// The C# counterpart of curl 8.23.0's <c>lib/ptrarray.c</c>, the growing array of objects that <c>unit3211</c>
/// checks: an add appends, a remove shifts the later objects down, and a get past the end gives null.
/// Curl has no such type, so the port keeps it beside the program that checks it; a null object is refused,
/// as the C <c>Curl_ptrarray_add</c> answers <c>CURLE_BAD_FUNCTION_ARGUMENT</c> for a null pointer.
/// </summary>
public sealed class PointerArray
{
    private readonly List<object> objects = [];

    /// <summary>How many objects are in the array, <c>Curl_ptrarray_count</c>.</summary>
    public int Count => objects.Count;

    /// <summary>Appends <paramref name="value"/>, <c>Curl_ptrarray_add</c>.</summary>
    /// <param name="value">The object.</param>
    /// <returns><see langword="false"/> for a null object, which is not added.</returns>
    public bool Add(object? value)
    {
        if (value is null)
        {
            return false;
        }

        objects.Add(value);
        return true;
    }

    /// <summary>The object at <paramref name="index"/>, <c>Curl_ptrarray_get</c>.</summary>
    /// <param name="index">The index.</param>
    /// <returns>The object, or <see langword="null"/> when the index is not below <see cref="Count"/>.</returns>
    public object? Get(uint index) => index < objects.Count ? objects[(int)index] : null;

    /// <summary>Removes the object at <paramref name="index"/>, <c>Curl_ptrarray_remove</c>, and moves the later ones down.</summary>
    /// <param name="index">The index.</param>
    /// <returns>The object removed, or <see langword="null"/> when the index is not below <see cref="Count"/>.</returns>
    public object? Remove(uint index)
    {
        object? removed = Get(index);
        if (removed is not null)
        {
            objects.RemoveAt((int)index);
        }

        return removed;
    }

    /// <summary>Removes every object, <c>Curl_ptrarray_clear</c>.</summary>
    public void Clear() => objects.Clear();
}
