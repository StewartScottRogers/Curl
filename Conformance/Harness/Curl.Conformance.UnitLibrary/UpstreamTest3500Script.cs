using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Curl.Conformance;

/// <summary>
/// Emulates upstream's <c>tests/libtest/test3500.pl</c> (curl 8.23.0), which case 3500 runs as a
/// precheck to write a hashed <c>known_hosts</c> file for the test <c>sshd</c>, without running Perl.
/// </summary>
/// <remarks>
/// The script takes the host's public key file, the <c>known_hosts</c> file to write and the target
/// (<c>[host]:port</c>); any other count prints the usage and exits 1. It reads the key file's first
/// line as <c>algorithm base64-key</c> (otherwise <c>Failed parsing SSH host public key</c>) and writes two
/// hashed entries salted with <c>curl-knownhosts-test</c> (<c>|1|salt|HMAC-SHA1(host, salt)</c>): one for
/// <c>unrelated.invalid</c> with a key of the other algorithm, and one for the target with the host's own key.
/// A file it cannot open prints Perl's <c>$!</c> and exits 1.
/// </remarks>
internal static class UpstreamTest3500Script
{
    /// <summary>The file name of the upstream script this class emulates.</summary>
    public const string ScriptName = "test3500.pl";

    private const string Salt = "curl-knownhosts-test";

    private const string RsaKey =
        "ssh-rsa AAAAB3NzaC1yc2EAAAADAQABAAABAQCgSyqrUP2xhqLqkyopVapoKeucYIp" +
        "ZXeUqj+Q9WLWyXka5re62Y3R/lxZUXtkJjlpdD2LNMFenNlDQvPaXH5Utllt+c3z" +
        "wOkOLy7RXX5S37SfQFm/0fPkZqoZfMDB6XDcwA4cakjCRn4oZyKs8dWAxoNaTtYc" +
        "nKKMJ6rmc8PttykJw9fwiKAjPyYf21/BMvWIzu9req+TrDA/Jcd2UAug94CikJIX" +
        "uwKmSYleAOo4eJWx8GyujgEgZn05eq+K1LSg9RqRVIxOdqjoE5K3abBfs0rmUuLd" +
        "MFh7nHseTFXYbKzpz46V7iZMfFuoyURrzVsqGUm+/m7dxBM98In12kOm3";

    private const string Ed25519Key =
        "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIAqmXRY8k+W9GtpWxYru6ELAXYHdXq" +
        "jf33ziITGTiJUN";

    private const string NoSuchFile = "No such file or directory\n";

    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant);

    /// <summary>Runs a <c>%PERL</c> line when its program is <c>test3500.pl</c>.</summary>
    /// <param name="arguments">The expanded line after the Perl program's name, starting with the script's path.</param>
    /// <returns>What the script did, or <see langword="null"/> when the line runs another program.</returns>
    public static UpstreamPerlOneLinerResult? Run(string arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        IReadOnlyList<string> words = UpstreamCommandLineSplitter.Split(arguments).Arguments;
        if (words.Count == 0 || Path.GetFileName(words[0]) != ScriptName)
        {
            return null;
        }

        return words.Count != 4
            ? new(1, $"Usage: {words[0]} host-public-key known-hosts-file target\n")
            : WriteKnownHosts(words[1], words[2], words[3]);
    }

    private static UpstreamPerlOneLinerResult WriteKnownHosts(string hostKeyFile, string knownHostsFile, string target)
    {
        if (!File.Exists(hostKeyFile))
        {
            return new(1, NoSuchFile);
        }

        string[] fields = Whitespace.Split(File.ReadLines(hostKeyFile).FirstOrDefault("").TrimEnd());
        string algorithm = fields[0];
        string data = fields.ElementAtOrDefault(1) ?? "";
        if (!IsTrue(algorithm) || !IsTrue(data))
        {
            return new(1, "Failed parsing SSH host public key\n");
        }

        return TryWrite(knownHostsFile, KnownHostsText(algorithm, data, target)) ? new(0, "") : new(1, NoSuchFile);
    }

    // An entry for another host with a key of the other algorithm, then the target's own.
    private static string KnownHostsText(string algorithm, string data, string target)
    {
        string otherKey = algorithm == "ssh-ed25519" ? RsaKey : Ed25519Key;
        string salt64 = Convert.ToBase64String(Encoding.ASCII.GetBytes(Salt));
        return $"|1|{salt64}|{Hash("unrelated.invalid")} {otherKey}\n|1|{salt64}|{Hash(target)} {algorithm} {data}\n";
    }

    // Perl's truth: neither the empty string nor "0".
    private static bool IsTrue(string value) => value.Length > 0 && value != "0";

    private static string Hash(string host) =>
        Convert.ToBase64String(HMACSHA1.HashData(Encoding.ASCII.GetBytes(Salt), Encoding.UTF8.GetBytes(host)));

    private static bool TryWrite(string path, string content)
    {
        if (!Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(path))))
        {
            return false;
        }

        File.WriteAllText(path, content);
        return true;
    }
}
