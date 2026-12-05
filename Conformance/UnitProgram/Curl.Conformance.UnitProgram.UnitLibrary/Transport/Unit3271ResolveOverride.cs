using System.Net;
using Curl.Conformance.UnitProgram.Hashes;
using Curl.Networking;

namespace Curl.Conformance.UnitProgram.Transport;

/// <summary>
/// The port of curl 8.23.0's <c>tests/unit/unit3271.c</c>: <c>CURLOPT_RESOLVE</c> over a host that is already in the
/// DNS cache, here <see cref="ResolveOverrides" />. The C program first checks that a cache key cut short at 255
/// characters still compares the whole host name (<c>dnsc_id_matches_entry</c>): a 257-character query does not match
/// a 255-character entry, an identical one does, and so does one that differs in case; a 255-character query does not
/// match a 257-character entry. Curl keys its overrides by the whole host and port, so the port parses an entry for
/// each of the two lengths and looks them up the same four ways. Then each of the two rows of the C table sets one
/// <c>test.com:80:&lt;address&gt;</c> entry and reads back the addresses for <c>test.com:80</c>, which must be that
/// row's address (the second row's <c>127.0.0.2</c> replacing the first's <c>127.0.0.1</c> is the defect the C
/// program was written for; the C rows each use a fresh cache, as the port's do). A row with any difference writes
/// the C program's line to standard error and counts one failure. The port adds the replacement itself: both rows' entries
/// in one option value must leave <c>127.0.0.2</c> for <c>test.com:80</c>, and every such entry is permanent.
/// </summary>
/// <param name="parse">Parses the <c>--resolve</c> entries; <see cref="ResolveOverrides.Parse" /> unless a test injects another.</param>
public sealed class Unit3271ResolveOverride(Func<IEnumerable<string>, ResolveOverrides> parse) : IUnitProgram
{
    private const int ShortHostLength = 255;

    private const int LongHostLength = 257;

    private static readonly (string OptionValue, string Host, int Port, string Address)[] Rows =
    [
        ("test.com:80:127.0.0.1", "test.com", 80, "127.0.0.1"),
        ("test.com:80:127.0.0.2", "test.com", 80, "127.0.0.2"),
    ];

    /// <summary>Creates the port over <see cref="ResolveOverrides.Parse" />.</summary>
    public Unit3271ResolveOverride()
        : this(ResolveOverrides.Parse)
    {
    }

    /// <inheritdoc />
    public string ProgramName => "unit3271";

    /// <inheritdoc />
    public Task<UnitProgramResult> RunAsync(UnitProgramContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        UnitChecks checks = new(context.StandardError, ProgramName);
        CheckLongHostNames(checks);
        for (int index = 0; index < Rows.Length; index++)
        {
            string? problem = FirstProblem(index, parse([Rows[index].OptionValue]));
            checks.FailUnless(problem is null, $"tests[{index}] failed. {problem}");
        }

        CheckReplacement(checks);
        return Task.FromResult(checks.Result);
    }

    private void CheckReplacement(UnitChecks checks)
    {
        ResolveOverrides replaced = parse(Rows.Select(row => row.OptionValue));
        checks.FailUnless(
            replaced.Find("test.com", 80)?.Select(address => address.ToString()).SequenceEqual(["127.0.0.2"]) == true,
            "the later entry for a host and port must replace the earlier one");
        checks.FailUnless(replaced.Entries.All(entry => entry.IsPermanent), "an entry set again must stay permanent");
    }

    private void CheckLongHostNames(UnitChecks checks)
    {
        string shortHost = new('a', ShortHostLength);
        string longHost = new('a', LongHostLength);
        ResolveOverrides shortEntry = parse([$"{shortHost}:80:127.0.0.1"]);
        ResolveOverrides longEntry = parse([$"{longHost}:80:127.0.0.1"]);
        checks.FailUnless(longEntry.Find(shortHost, 80) is null, "short query must not match longer cached hostname");
        checks.FailUnless(shortEntry.Find(longHost, 80) is null, "long query must not match shorter cached hostname");
        checks.FailUnless(longEntry.Find(longHost, 80) is not null, "identical long hostname must match");
        checks.FailUnless(longEntry.Find("A" + longHost[1..], 80) is not null, "long hostname lookup must remain case insensitive");
    }

    /// <summary>The C program's first failure text for row <paramref name="index" />, or <see langword="null" /> when it passes.</summary>
    private static string? FirstProblem(int index, ResolveOverrides overrides)
    {
        (_, string host, int port, string expected) = Rows[index];
        IReadOnlyList<IPAddress> addresses = overrides.Find(host, port) ?? [];
        if (addresses.Count == 0)
        {
            return $"the retrieved addr is NULL but tests[{index}].address[0] is {expected}.";
        }

        string retrieved = addresses[0].ToString();
        if (!string.Equals(retrieved, expected, StringComparison.OrdinalIgnoreCase))
        {
            return $"the retrieved addr {retrieved} is not equal to tests[{index}].address[0] {expected}.";
        }

        return addresses.Count == 1 ? null : $"the retrieved addr is {addresses[1]} but tests[{index}].address[1] is NULL.";
    }
}
