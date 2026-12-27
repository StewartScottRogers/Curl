using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// The <c>[DNS] get Nth result for H:P</c> lines curl 8.24.0 writes as happy eyeballing asks its DNS filter for the next
/// address of a family, IPv6 first and then the families in turn (measured, BL-7454 Notes). curl asks whether more is
/// left twice after each <c>Trying</c>, and writes the request that finds the address of a further attempt twice.
/// </summary>
/// <param name="host">The host the filter resolved.</param>
/// <param name="port">The port it resolved it for.</param>
/// <param name="ipv6Family">The platform's number for IPv6, which the lines give as <c>family=</c>.</param>
internal sealed class DnsAddressRequestTrace(string host, int port, int ipv6Family)
{
    private const int Ipv4Family = 2;
    private const string TryingPrefix = "  Trying ";
    private const string ConnectToPrefix = "connect to ";
    private const string Ipv6ListPrefix = "IPv6: ";
    private const string Ipv4ListPrefix = "IPv4: ";

    private int _ipv6Count = CountOfLiteral(host, AddressFamily.InterNetworkV6);
    private int _ipv4Count = CountOfLiteral(host, AddressFamily.InterNetwork);
    private int _ipv6Next;
    private int _ipv4Next;
    private bool _attempted;
    private bool _lastWasIpv6;

    /// <summary>Gives the platform's number for IPv6: 23 on Windows, 30 on macOS and 10 on Linux.</summary>
    /// <param name="onWindows">Whether the platform is Windows.</param>
    /// <param name="onMacOs">Whether the platform is macOS.</param>
    /// <returns>The number.</returns>
    public static int Ipv6FamilyNumber(bool onWindows, bool onMacOs)
    {
        if (onWindows)
        {
            return 23;
        }

        return onMacOs ? 30 : 10;
    }

    /// <summary>Gives the lines written before <paramref name="text" />: the first attempt's requests, before its <c>Trying</c> line.</summary>
    /// <param name="text">The line about to be written.</param>
    /// <returns>The lines, none for any other line.</returns>
    public IReadOnlyList<string> Before(string text)
    {
        List<string> lines = [];
        if (!_attempted && text.StartsWith(TryingPrefix, StringComparison.Ordinal))
        {
            RequestNext(lines, ipv6First: true);
        }

        return lines;
    }

    /// <summary>
    /// Gives the lines written after <paramref name="text" />: after <c>Trying</c>, the question whether another address
    /// is left, twice; after an attempt's <c>connect to ... failed</c>, the request for the next one, the line that finds
    /// one twice. Also reads the address counts from the <c>IPv6:</c> and <c>IPv4:</c> lines.
    /// </summary>
    /// <param name="text">The line just written.</param>
    /// <returns>The lines, none for any other line.</returns>
    public IReadOnlyList<string> After(string text)
    {
        List<string> lines = [];
        if (text.StartsWith(TryingPrefix, StringComparison.Ordinal))
        {
            _attempted = true;
            _lastWasIpv6 = text[TryingPrefix.Length..].StartsWith('[');
            AskWhetherMoreIsLeft(lines);
            AskWhetherMoreIsLeft(lines);
        }
        else if (text.StartsWith(ConnectToPrefix, StringComparison.Ordinal))
        {
            if (RequestNext(lines, ipv6First: !_lastWasIpv6))
            {
                lines.Add(lines[^1]);
            }
        }
        else
        {
            ReadCount(text);
        }

        return lines;
    }

    private static int CountOfLiteral(string host, AddressFamily family) =>
        IPAddress.TryParse(host.Trim('[', ']'), out var address) && address.AddressFamily == family ? 1 : 0;

    private static int CountOfList(string list) => list == "(none)" ? 0 : list.Split(", ").Length;

    private void ReadCount(string text)
    {
        if (text.StartsWith(Ipv6ListPrefix, StringComparison.Ordinal))
        {
            _ipv6Count = CountOfList(text[Ipv6ListPrefix.Length..]);
        }
        else if (text.StartsWith(Ipv4ListPrefix, StringComparison.Ordinal))
        {
            _ipv4Count = CountOfList(text[Ipv4ListPrefix.Length..]);
        }
    }

    // Asks one family for its next address and, when it has none, the other; whether either had one.
    private bool RequestNext(List<string> lines, bool ipv6First) =>
        TryRequest(lines, ipv6First) || TryRequest(lines, !ipv6First);

    private bool TryRequest(List<string> lines, bool ipv6)
    {
        lines.Add(ipv6 ? Line(_ipv6Next, ipv6Family) : Line(_ipv4Next, Ipv4Family));
        if (ipv6 && _ipv6Next < _ipv6Count)
        {
            _ipv6Next++;
            return true;
        }

        if (!ipv6 && _ipv4Next < _ipv4Count)
        {
            _ipv4Next++;
            return true;
        }

        return false;
    }

    private void AskWhetherMoreIsLeft(List<string> lines)
    {
        lines.Add(Line(_ipv4Next, Ipv4Family));
        if (_ipv4Next >= _ipv4Count)
        {
            lines.Add(Line(_ipv6Next, ipv6Family));
        }
    }

    private string Line(int index, int family) =>
        string.Create(CultureInfo.InvariantCulture, $"[DNS] get {index}th result for {host}:{port}, family={family}, dns=1");
}
