using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Ssh.HostKeys;

namespace Curl.Ssh.HostKeys;

/// <summary>
/// An OpenSSH known-hosts file as libssh2 1.11.1 reads it for curl 8.21.0
/// (<c>libssh2_knownhost_readfile</c>), and the two lookups curl makes in it: the entry
/// that narrows the host-key list before the handshake, and the check of the server's
/// host key after it. Measured 2026-09-29 against the Windows reference build (BL-566).
/// </summary>
/// <remarks>
/// <para>
/// A line is <c>names keytype key [comment]</c>. Blank lines and lines starting with
/// <c>#</c> are skipped. <c>names</c> is a comma-separated list of plain names, each one
/// entry, or one hashed name <c>|1|salt|hash</c>. A marker line, <c>@revoked</c> or
/// <c>@cert-authority</c>, is read as an entry for a host named after the marker, so it
/// names no real host: a revoked key alone is not found, and a plain entry for the same
/// key beside it still matches.
/// </para>
/// <para>
/// The first line libssh2 cannot parse (no key, or fewer than 20 characters after the
/// names, or a hashed name whose base64 is broken) ends the reading: entries before it
/// stay and every line after it is dropped. On Windows a CR LF line end reads as LF, as curl's
/// text-mode <c>fopen</c> reads it; elsewhere the CR stays, so it is part of a key that ends its
/// line, which then does not match (curl 8.24.0, STD-577, ADR-2012).
/// </para>
/// </remarks>
internal sealed class KnownHostsFile
{
    private const string HashedNamePrefix = "|1|";

    private const int ShortestKeyPart = 20;

    // libssh2's fopen(filename, "w") creates the file 0666, narrowed by the umask.
    private const UnixFileMode CreateMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.OtherRead | UnixFileMode.OtherWrite;

    private static readonly char[] Whitespace = [' ', '\t'];

    private static readonly UTF8Encoding Utf8WithoutMark = new(encoderShouldEmitUTF8Identifier: false);

    private readonly List<KnownHostsEntry> entries;

    private KnownHostsFile(List<KnownHostsEntry> entries, bool readFailed)
    {
        this.entries = entries;
        ReadFailed = readFailed;
    }

    /// <summary>
    /// Gets a value indicating whether libssh2 would report the file unread: it could not be
    /// opened, or a line could not be parsed. curl notes it under <c>-v</c> and carries on
    /// with the entries read (ADR-0262).
    /// </summary>
    internal bool ReadFailed { get; }

    /// <summary>
    /// Gets the entries read, in libssh2's order: lines top to bottom, and a line's plain
    /// names last to first.
    /// </summary>
    internal IReadOnlyList<KnownHostsEntry> Entries => entries;

    /// <summary>
    /// Reads a known-hosts file's text, each line ending at its LF: a CR before it is part of the line.
    /// </summary>
    /// <param name="text">The file's content.</param>
    /// <returns>The entries up to the first line that cannot be parsed.</returns>
    internal static KnownHostsFile Parse(string text)
    {
        List<KnownHostsEntry> entries = [];
        foreach (string line in text.Split('\n'))
        {
            if (!TryReadLine(line, entries))
            {
                return new KnownHostsFile(entries, readFailed: true);
            }
        }

        return new KnownHostsFile(entries, readFailed: false);
    }

    /// <summary>
    /// Opens and reads the known-hosts file at <paramref name="path" />. A file that cannot
    /// be opened reads as empty, as curl only notes it under <c>-v</c> and carries on, so
    /// every host is then not found.
    /// </summary>
    /// <param name="fileSystem">Where the file is opened.</param>
    /// <param name="path">The file's path, from <see cref="SshOptions.KnownHostsPath" />.</param>
    /// <param name="readsInTextMode">Whether a CR LF line end reads as LF, as C's text mode does on Windows and nowhere else.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The file's entries.</returns>
    internal static async ValueTask<KnownHostsFile> LoadAsync(IFileSystem fileSystem, string path, bool readsInTextMode, CancellationToken cancellationToken)
    {
        FileOpenResult opened = await fileSystem.OpenForReadAsync(path, cancellationToken).ConfigureAwait(false);
        if (opened.Content is not { } content)
        {
            return new KnownHostsFile([], readFailed: true);
        }

        await using (content.ConfigureAwait(false))
        {
            using StreamReader reader = new(content, Utf8WithoutMark, detectEncodingFromByteOrderMarks: false);
            string text = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            return Parse(readsInTextMode ? text.Replace("\r\n", "\n", StringComparison.Ordinal) : text);
        }
    }

    /// <summary>
    /// Finds the entry curl 8.24.0 narrows the host-key list by: the first entry that is plain and
    /// equals <paramref name="host" />, is <c>[name]:port</c> with this port and a <c>name</c>
    /// equal to <paramref name="host" /> (curl 8.24.0 also compares the length; 8.23.0 took a prefix), or is
    /// hashed and has a key that <c>libssh2_knownhost_checkp</c> finds for <paramref name="host" />
    /// among the entries of its type (a hashed name cannot be read, so curl asks libssh2 whether
    /// the host has that very key). A <c>[</c> entry without <c>]:</c> is skipped.
    /// </summary>
    /// <param name="host">The URL's host name.</param>
    /// <param name="port">The port connected to, 22 included.</param>
    /// <returns>The entry, or <see langword="null" /> when none names the host.</returns>
    internal KnownHostsEntry? FindNarrowingEntry(string host, int port) =>
        entries.FirstOrDefault(entry => entry.PlainName is { } name ? NamesHostForNarrowing(name, host, port) : HostHasKeyOf(entry, host, port));

    /// <summary>
    /// Checks the server's host key as <c>libssh2_knownhost_checkp</c> does for curl: on a
    /// port other than 22 the entries are searched for <c>[host]:port</c> first and then
    /// for <c>host</c>; on port 22 for <c>host</c> alone. An entry takes part only when its
    /// key type is the host key's and both are recognized; the first whose key text equals
    /// the host key's base64 is a match, and without one, any that took part is a mismatch.
    /// </summary>
    /// <param name="host">The URL's host name.</param>
    /// <param name="port">The port connected to.</param>
    /// <param name="hostKey">The server's host key blob, <c>K_S</c>.</param>
    /// <returns>The outcome.</returns>
    internal KnownHostsCheck Check(string host, int port, byte[] hostKey) => Lookup(host, port, hostKey).Check;

    /// <summary>
    /// Checks the server's host key as <see cref="Check" /> does, and also returns the key
    /// text of the entry libssh2 hands curl for its <c>-v</c> line: the matching entry, or
    /// on a mismatch the first entry that took part (ADR-0262).
    /// </summary>
    /// <param name="host">The URL's host name.</param>
    /// <param name="port">The port connected to.</param>
    /// <param name="hostKey">The server's host key blob, <c>K_S</c>.</param>
    /// <returns>The outcome and the entry's key text, <see langword="null" /> when not found.</returns>
    internal KnownHostsLookup Lookup(string host, int port, byte[] hostKey)
    {
        KnownHostKeyType type = KnownHostKeyTypeNames.FromName(SshKeyBlobReader.ReadKeyTypeName(hostKey));
        string key = Convert.ToBase64String(hostKey);
        List<KnownHostsEntry> candidates = EntriesNaming(host, port, type);
        if (candidates.Count == 0)
        {
            return new KnownHostsLookup(KnownHostsCheck.NotFound, null);
        }

        KnownHostsEntry? match = candidates.Find(entry => entry.Key == key);
        return match is null
            ? new KnownHostsLookup(KnownHostsCheck.Mismatch, candidates[0].Key) { Entry = candidates[0] }
            : new KnownHostsLookup(KnownHostsCheck.Match, match.Key) { Entry = match };
    }

    /// <summary>
    /// Adds the server's host key as libssh2.c's <c>ssh_knownhost</c> does for an accepted key
    /// that did not match: <c>libssh2_knownhost_add</c> of the URL's host name, plain and
    /// without the port, after the entry <c>CURLKHSTAT_FINE_REPLACE</c> deletes.
    /// </summary>
    /// <param name="host">The URL's host name.</param>
    /// <param name="hostKey">The server's host key blob, <c>K_S</c>.</param>
    /// <param name="replaced">The entry to delete first, or <see langword="null" />.</param>
    /// <returns>A new file with the entries in libssh2's order, the new one last.</returns>
    internal KnownHostsFile WithHostKey(string host, byte[] hostKey, KnownHostsEntry? replaced)
    {
        string typeName = SshKeyBlobReader.ReadKeyTypeName(hostKey);
        List<KnownHostsEntry> kept = [.. entries.Where(entry => !ReferenceEquals(entry, replaced))];
        kept.Add(new KnownHostsEntry(host, [], [], KnownHostKeyTypeNames.FromName(typeName), Convert.ToBase64String(hostKey)) { TypeName = typeName });
        return new KnownHostsFile(kept, ReadFailed);
    }

    /// <summary>
    /// The file's text as <c>libssh2_knownhost_writefile</c> writes it: one line per entry,
    /// in order, each ended with <paramref name="lineEnding" />.
    /// </summary>
    /// <param name="lineEnding">The line ending: libssh2's text-mode <c>fopen</c> writes CRLF on Windows, LF elsewhere.</param>
    /// <returns>The text.</returns>
    internal string ToText(string lineEnding) =>
        string.Concat(entries.Select(entry => entry.ToLine() + lineEnding));

    /// <summary>
    /// Rewrites the known-hosts file with every entry, as <c>libssh2_knownhost_writefile</c>
    /// does for <c>CURLKHSTAT_FINE_ADD_TO_FILE</c> and <c>CURLKHSTAT_FINE_REPLACE</c>; a file
    /// that cannot be opened or written gets curl's <c>WARNING: writing &lt;path&gt; failed</c>
    /// line, and the key stays accepted.
    /// </summary>
    /// <param name="fileSystem">Where the file is written.</param>
    /// <param name="path">The file's path, from <see cref="SshOptions.KnownHostsPath" />.</param>
    /// <param name="events">Where the warning goes.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the file is written or the warning reported.</returns>
    internal async ValueTask WriteAsync(IFileSystem fileSystem, string path, ITransferEvents events, CancellationToken cancellationToken)
    {
        FileOpenResult opened = await fileSystem.OpenForWriteAsync(path, FileWriteMode.Truncate, CreateMode, cancellationToken).ConfigureAwait(false);
        if (opened.Content is not { } content)
        {
            events.ReportInfo(SshInfoLines.KnownHostsWriteFailed(path));
            return;
        }

        await using (content.ConfigureAwait(false))
        {
            try
            {
                await content.WriteAsync(Utf8WithoutMark.GetBytes(ToText(Environment.NewLine)), cancellationToken).ConfigureAwait(false);
            }
            catch (IOException)
            {
                events.ReportInfo(SshInfoLines.KnownHostsWriteFailed(path));
            }
        }
    }

    // libssh2_knownhost_checkp of the entry's own key and type for the host: the entries of that type that name the
    // host ([host]:port first, off port 22) are searched for the key, and a match is all curl takes.
    private bool HostHasKeyOf(KnownHostsEntry stored, string host, int port) =>
        EntriesNaming(host, port, stored.KeyType).Any(entry => entry.Key == stored.Key);

    // The entries of the key type that name the host, as libssh2_knownhost_check walks them: on a port other than 22
    // [host]:port first and then host, on port 22 host alone. An unrecognized type takes part in nothing.
    private List<KnownHostsEntry> EntriesNaming(string host, int port, KnownHostKeyType type)
    {
        string[] names = port == 22 ? [host] : [$"[{host}]:{port}", host];
        return [.. names.SelectMany(name => entries.Where(entry => entry.Names(name)))
            .Where(entry => type != KnownHostKeyType.Unknown && entry.KeyType == type)];
    }

    private static bool NamesHostForNarrowing(string name, string host, int port)
    {
        if (!name.StartsWith('['))
        {
            return name == host;
        }

        int end = name.IndexOf("]:", StringComparison.Ordinal);
        return end >= 0 && LeadingNumber(name[(end + 2)..]) == port && name[1..end] == host;
    }

    private static int LeadingNumber(string text)
    {
        string digits = new([.. text.TakeWhile(char.IsAsciiDigit)]);
        return int.TryParse(digits, out int number) ? number : 0;
    }

    private static bool TryReadLine(string line, List<KnownHostsEntry> entries)
    {
        string trimmed = line.TrimStart(Whitespace);
        if (trimmed.Length == 0 || trimmed[0] == '#')
        {
            return true;
        }

        int namesEnd = trimmed.IndexOfAny(Whitespace);
        string keyPart = namesEnd < 0 ? string.Empty : trimmed[namesEnd..].TrimStart(Whitespace);
        if (keyPart.Length < ShortestKeyPart)
        {
            return false;
        }

        return TryAddNames(trimmed[..namesEnd], ReadKey(keyPart), entries);
    }

    // The entry the line's key part makes, with no name yet: libssh2 keeps the type's name and
    // the comment after the key to write the line back.
    private static KnownHostsEntry ReadKey(string keyPart)
    {
        if (char.IsAsciiDigit(keyPart[0]))
        {
            return new KnownHostsEntry(null, [], [], KnownHostKeyType.Rsa1, keyPart);
        }

        int typeEnd = keyPart.IndexOfAny(Whitespace);
        string typeName = typeEnd < 0 ? keyPart : keyPart[..typeEnd];
        string rest = typeEnd < 0 ? string.Empty : keyPart[typeEnd..].TrimStart(Whitespace);
        int keyEnd = rest.IndexOfAny(Whitespace);
        return new KnownHostsEntry(null, [], [], KnownHostKeyTypeNames.FromName(typeName), keyEnd < 0 ? rest : rest[..keyEnd])
        {
            TypeName = typeName,
            Comment = keyEnd < 0 ? null : rest[keyEnd..].TrimStart(Whitespace),
        };
    }

    private static bool TryAddNames(string names, KnownHostsEntry key, List<KnownHostsEntry> entries)
    {
        if (!names.StartsWith(HashedNamePrefix, StringComparison.Ordinal))
        {
            entries.AddRange(names.Split(',').Reverse().Select(name => key with { PlainName = name }));
            return true;
        }

        string saltAndHash = names[HashedNamePrefix.Length..];
        int separator = saltAndHash.IndexOf('|', StringComparison.Ordinal);
        if (separator < 0)
        {
            return true;
        }

        if (!Libssh2Base64.TryDecode(saltAndHash[..separator], out byte[]? salt)
            || !Libssh2Base64.TryDecode(saltAndHash[(separator + 1)..], out byte[]? hash))
        {
            return false;
        }

        entries.Add(key with { Salt = salt!, NameHash = hash! });
        return true;
    }
}
