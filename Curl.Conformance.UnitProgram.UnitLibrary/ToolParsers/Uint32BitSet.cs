using System.Numerics;

namespace Curl.Conformance.UnitProgram.ToolParsers;

/// <summary>
/// The C# counterpart of curl 8.23.0's <c>lib/uint-bset.c</c>, the bitset of 32-bit numbers that <c>unit3211</c>
/// checks: 64 numbers to a slot, a capacity that is the slot count times 64, and a resize that keeps the numbers
/// below the new capacity. Curl has no such type, so the port keeps it beside the program that checks it; the
/// C program's <c>first_slot_used</c> scan hint is left out, as nothing it reads can tell.
/// </summary>
public sealed class Uint32BitSet
{
    private ulong[] slots = [];

    /// <summary>The numbers the set can hold, <c>uint32_bset_capacity</c>: 0 up to this minus one.</summary>
    public uint Capacity => (uint)slots.Length * 64;

    /// <summary>How many numbers are in the set, <c>Curl_uint32_bset_count</c>.</summary>
    public uint Count => (uint)slots.Sum(slot => BitOperations.PopCount(slot));

    /// <summary>Sets the capacity to <paramref name="capacity"/> rounded up to a multiple of 64, as <c>Curl_uint32_bset_resize</c> does, keeping each number below it.</summary>
    /// <param name="capacity">The numbers the set must hold.</param>
    public void Resize(uint capacity)
    {
        int slotCount = (int)Math.Min(((ulong)capacity + 63) / 64, uint.MaxValue / 64);
        Array.Resize(ref slots, slotCount);
    }

    /// <summary>Removes every number, <c>Curl_uint32_bset_clear</c>.</summary>
    public void Clear() => Array.Clear(slots);

    /// <summary>Adds <paramref name="number"/>, <c>Curl_uint32_bset_add</c>.</summary>
    /// <param name="number">The number.</param>
    /// <returns><see langword="false"/> when it is at or above the capacity.</returns>
    public bool Add(uint number)
    {
        if (number / 64 >= slots.Length)
        {
            return false;
        }

        slots[number / 64] |= 1UL << (int)(number % 64);
        return true;
    }

    /// <summary>Removes <paramref name="number"/> when it is there, <c>Curl_uint32_bset_remove</c>.</summary>
    /// <param name="number">The number.</param>
    public void Remove(uint number)
    {
        if (number / 64 < slots.Length)
        {
            slots[number / 64] &= ~(1UL << (int)(number % 64));
        }
    }

    /// <summary>Whether <paramref name="number"/> is in the set, <c>Curl_uint32_bset_contains</c>.</summary>
    /// <param name="number">The number.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool Contains(uint number) => number / 64 < slots.Length && (slots[number / 64] & (1UL << (int)(number % 64))) != 0;

    /// <summary>The smallest number in the set, <c>Curl_uint32_bset_first</c>.</summary>
    /// <param name="first">The number; <see cref="uint.MaxValue"/> when the set is empty.</param>
    /// <returns><see langword="false"/> when the set is empty.</returns>
    public bool TryGetFirst(out uint first) => TryGetNext(uint.MaxValue, out first, includeStart: true);

    /// <summary>The smallest number above <paramref name="last"/>, <c>Curl_uint32_bset_next</c>.</summary>
    /// <param name="last">The number to look past.</param>
    /// <param name="next">The number; <see cref="uint.MaxValue"/> when there is none.</param>
    /// <returns><see langword="false"/> when no number is above <paramref name="last"/>.</returns>
    public bool TryGetNext(uint last, out uint next) => TryGetNext(last, out next, includeStart: false);

    private bool TryGetNext(uint last, out uint next, bool includeStart)
    {
        uint from = includeStart ? 0 : unchecked(last + 1);
        for (long slot = from / 64; slot < slots.Length; slot++)
        {
            int skipped = slot == from / 64 ? (int)(from % 64) : 0;
            ulong remaining = slots[slot] >> skipped;
            if (remaining != 0)
            {
                next = (uint)((slot * 64) + skipped + BitOperations.TrailingZeroCount(remaining));
                return true;
            }
        }

        next = uint.MaxValue;
        return false;
    }
}
