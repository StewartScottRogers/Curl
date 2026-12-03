using System.Globalization;
using Curl.Conformance.UnitProgram.Hashes;

namespace Curl.Conformance.UnitProgram.ToolParsers;

/// <summary>
/// Port of curl 8.23.0's <c>tests/unit/unit3211.c</c>: the checks of <see cref="Uint32BitSet"/> over its two
/// number lists, then of <see cref="U8StringSet"/>, <see cref="U32PointerSet"/> and <see cref="PointerArray"/>,
/// each failed check written to standard error and counted, as <c>fail_unless</c> does. The C program's
/// <c>t3211_strcmp</c> passes a missing string where one is expected, as it answers a mismatch of one null with
/// zero; every string and object is compared strictly here.
/// </summary>
public sealed class Unit3211UintSets : IUnitProgram
{
    private static readonly uint[] SpreadNumbers = [0, 1, 4, 17, 63, 64, 65, 66, 90, 99];

    private static readonly uint[] FullSlotNumbers = [.. Enumerable.Range(64, 64).Select(number => (uint)number)];

    /// <inheritdoc/>
    public string ProgramName => "unit3211";

    /// <inheritdoc/>
    public Task<UnitProgramResult> RunAsync(UnitProgramContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        UnitChecks checks = new(context.StandardError, ProgramName);
        CheckBitSet(checks, context.StandardError, "s1", 100, SpreadNumbers);
        CheckBitSet(checks, context.StandardError, "s2", 1000, FullSlotNumbers);
        CheckStringSet(checks);
        CheckPointerSet(checks);
        CheckPointerArray(checks);
        return Task.FromResult(checks.Result);
    }

    private static bool Holds(string expected, object? actual) => expected.Equals(actual);

    private static string Text(uint number) => number.ToString(CultureInfo.InvariantCulture);

    private static void CheckBitSet(UnitChecks checks, TextWriter standardError, string name, uint capacity, uint[] numbers)
    {
        standardError.WriteLine($"test {name}, capacity={capacity}, {numbers.Length} numbers");
        Uint32BitSet set = new();
        set.Resize(capacity);
        checks.FailUnless(set.Capacity == (capacity + 63) / 64 * 64, "wrong capacity");
        set.Clear();
        checks.FailUnless(set.Count == 0, "set count is not 0");
        AddAll(checks, set, numbers);
        IterateAll(checks, set, numbers);
        checks.FailUnless(!set.Add(set.Capacity), "add out of range worked");
        checks.FailUnless(set.Count == numbers.Length, "set count is wrong");
        RemoveEverySecond(checks, set, numbers);
        set.Clear();
        checks.FailUnless(set.Count == 0, "set count is not 0");
        checks.FailUnless(numbers.All(number => !set.Contains(number)), "unexpectedly there");
        ResizeKeepsNumbers(checks, set, capacity, numbers);
    }

    private static void AddAll(UnitChecks checks, Uint32BitSet set, uint[] numbers)
    {
        for (int index = 0; index < numbers.Length; index++)
        {
            checks.FailUnless(set.Add(numbers[index]), "failed to add");
            checks.FailUnless(numbers.Skip(index + 1).All(number => !set.Contains(number)), "unexpectedly found");
        }

        checks.FailUnless(numbers.All(set.Contains), "failed presence check");
    }

    private static void IterateAll(UnitChecks checks, Uint32BitSet set, uint[] numbers)
    {
        checks.FailUnless(set.TryGetFirst(out uint number), "first failed");
        checks.FailUnless(number == numbers[0], "first not correct number");
        for (int index = 1; index < numbers.Length; index++)
        {
            checks.FailUnless(set.TryGetNext(number, out number), "next failed");
            checks.FailUnless(number == numbers[index], $"next not correct number: expected next to be {Text(numbers[index])}, not {Text(number)}");
        }
    }

    private static void RemoveEverySecond(UnitChecks checks, Uint32BitSet set, uint[] numbers)
    {
        for (int index = 0; index < numbers.Length; index += 2)
        {
            set.Remove(numbers[index]);
            checks.FailUnless(!set.Contains(numbers[index]), "unexpectedly found");
        }

        for (int index = 1; index < numbers.Length; index += 2)
        {
            checks.FailUnless(set.Contains(numbers[index]), "unexpectedly gone");
        }

        checks.FailUnless(set.Count == numbers.Length / 2, "set count is wrong");
    }

    private static void ResizeKeepsNumbers(UnitChecks checks, Uint32BitSet set, uint capacity, uint[] numbers)
    {
        foreach (uint number in numbers)
        {
            checks.FailUnless(set.Add(number), "failed to add");
        }

        set.Resize(capacity * 2);
        checks.FailUnless(numbers.All(set.Contains), "unexpectedly lost");
        set.Resize(capacity);
        checks.FailUnless(numbers.All(set.Contains), "unexpectedly lost");
        set.Resize(capacity / 2);
        uint[] remaining = [.. numbers.Where(number => number < set.Capacity)];
        checks.FailUnless(remaining.Length == set.Count, "set count(halved) wrong");
        checks.FailUnless(numbers.Take(remaining.Length).All(set.Contains), "unexpectedly lost");
    }

    private static void CheckStringSet(UnitChecks checks)
    {
        U8StringSet set = new();
        checks.FailUnless(set.Count == 0, "initial strset not empty");
        set.Set(0, "123");
        checks.FailUnless(set.Get(0) == "123", "wrong get1");
        set.Set(0, "456");
        checks.FailUnless(set.Get(0) == "456", "wrong get2");
        set.Unset(0);
        checks.FailUnless(set.Get(0) is null, "unset failed");

        // Initial size is 8, add 8 hash collisions.
        for (int step = 0; step < 8; step++)
        {
            SetNumbered(set, (byte)((8 * step) + 3));
        }

        checks.FailUnless(AllNumbered(set, 8, skipped: -1), "wrong get loop4");

        // Remove collided entry 2, check again.
        set.Unset(19);
        checks.FailUnless(set.Get(19) is null, "unset2 failed");
        checks.FailUnless(AllNumbered(set, 8, skipped: 2), "wrong get loop6");

        // Add entry 2 again, check.
        SetNumbered(set, 19);
        checks.FailUnless(AllNumbered(set, 8, skipped: -1), "wrong re-add 2 get");

        // Add a 9th, set grows.
        checks.FailUnless(set.Count == 8, "wrong count pre add 5");
        SetNumbered(set, 39);
        checks.FailUnless(set.Get(39) == "str-39" & AllNumbered(set, 8, skipped: -1), "wrong get loop5");
        checks.FailUnless(set.Count == 9, "wrong count after add 5");
        set.Clear();

        // Make a full set.
        for (int id = 0; id <= byte.MaxValue; id++)
        {
            SetNumbered(set, (byte)id);
        }

        checks.FailUnless(Enumerable.Range(0, 256).All(id => set.Get((byte)id) == "str-" + id.ToString(CultureInfo.InvariantCulture)), "wrong get loop256");
        set.Clear();
        checks.FailUnless(set.Count == 0, "cleared strset not empty");
    }

    private static void SetNumbered(U8StringSet set, byte id) => set.Set(id, "str-" + id.ToString(CultureInfo.InvariantCulture));

    /// <summary>Whether the first <paramref name="count"/> ids of the collision series, 3, 11, 19 and on, hold their numbered string, but the id at <paramref name="skipped"/>.</summary>
    private static bool AllNumbered(U8StringSet set, int count, int skipped) =>
        Enumerable.Range(0, count).Where(step => step != skipped).All(step =>
        {
            byte id = (byte)((8 * step) + 3);
            return set.Get(id) == "str-" + id.ToString(CultureInfo.InvariantCulture);
        });

    private static void CheckPointerSet(UnitChecks checks)
    {
        U32PointerSet set = new();
        checks.FailUnless(set.Count == 0, "initial ptrset not empty");
        set.Set(0, "123");
        checks.FailUnless(Holds("123", set.Get(0)), "ptrset wrong get1");
        set.Set(0, "456");
        checks.FailUnless(Holds("456", set.Get(0)), "ptrset wrong get2");
        set.Unset(0);
        checks.FailUnless(set.Get(0) is null, "ptrset unset failed");

        // Initial size is 64, add 64 hash collisions.
        for (uint step = 0; step < 64; step++)
        {
            set.Set((64 * step) + 3, "loop64");
        }

        checks.FailUnless(Enumerable.Range(0, 64).All(step => Holds("loop64", set.Get((uint)((64 * step) + 3)))), "ptrset wrong get loop64");

        // Remove collided entry 2, check again.
        set.Unset((64 * 2) + 3);
        checks.FailUnless(set.Get((64 * 2) + 3) is null, "ptrset unset2 failed");

        // Add entry 2 again, check.
        set.Set((64 * 2) + 3, "loop64b");
        checks.FailUnless(Holds("loop64b", set.Get((64 * 2) + 3)), "ptrset wrong re-add 2 get");

        // Add a 65th, set grows.
        checks.FailUnless(set.Count == 64, "ptrset wrong count pre add 5");
        set.Set((65 * 4) + 3, "add65");
        checks.FailUnless(Holds("add65", set.Get((65 * 4) + 3)), "ptrset wrong result after add65");
        checks.FailUnless(set.Count == 65, "wrong count after add65");
        set.Clear();
        checks.FailUnless(set.Count == 0, "ptrset cleared not empty");
    }

    private static void CheckPointerArray(UnitChecks checks)
    {
        PointerArray array = new();
        object zero = new();
        object one = new();
        checks.FailUnless(array.Count == 0, "ptrarray init not empty");
        checks.FailUnless(array.Add(zero), "ptrarray add0 failed");
        checks.FailUnless(ReferenceEquals(array.Get(0), zero), "ptrarray get0 failed");
        checks.FailUnless(array.Count == 1, "ptrarray add0 count wrong");
        checks.FailUnless(array.Add(one), "ptrarray add1 failed");
        checks.FailUnless(ReferenceEquals(array.Get(1), one), "ptrarray get1 failed");
        checks.FailUnless(array.Count == 2, "ptrarray add1 count wrong");
        array.Remove(0);
        checks.FailUnless(array.Count == 1, "ptrarray rem count wrong");
        checks.FailUnless(array.Get(1) is null, "ptrarray rem+get1 not NULL");
        checks.FailUnless(ReferenceEquals(array.Get(0), one), "ptrarray rem+get0 failed");
        array.Remove(0);
        checks.FailUnless(array.Count == 0, "ptrarray rem2 count wrong");

        bool allAdded = true;
        for (uint index = 0; index < 300; index++)
        {
            allAdded &= array.Add((index & 1) != 0 ? one : zero);
        }

        checks.FailUnless(allAdded, "ptrarray loop add failed");
        checks.FailUnless(array.Count == 300, "ptrarray loop count wrong");
        checks.FailUnless(Enumerable.Range(0, 300).All(index => ReferenceEquals(array.Get((uint)index), (index & 1) != 0 ? one : zero)), "ptrarray loop get failed");
        array.Clear();
        checks.FailUnless(array.Count == 0, "ptrarray clear not empty");
    }
}
