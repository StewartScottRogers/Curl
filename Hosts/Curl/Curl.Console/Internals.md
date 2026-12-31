# Curl.Console: internals

How this project works, by type and feature. Its rules are in `CLAUDE.md` beside this file.

Phase 1. The entry point, published native ahead-of-time as a single file so it
drops onto PATH as `curl.exe`.

This project has no `.UnitLibrary` suffix, because it is an executable rather than
a library. `Curl.Api`, `Curl.Config`, `Curl.Mcp` and `Libcurl` lack the suffix too,
as the root `CLAUDE.md` lists.

It is also the only project that references every library: composing the services
is its job. It references `Libcurl`, not `Curl.Engine.UnitLibrary`: the engine comes to it
transitively through `Libcurl`'s own reference, and a transfer reaches it through the
`CurlLibrary` that `ToolCurlEngine` gets from `CurlGlobal.Init` (BL-2454, ADR-0629). The engine
types it still names (`EngineComposition`, `TransferPerformer` and the like) are the tool's
`ICurlEngine` built from the engine's parts. `CurlComposition` is the composition root, written as plain constructor
calls - no container, no reflection, no assembly scanning, so native AOT sees every
type. It keeps `CreateRunner` and the runner wiring; the factories that build the protocol
handlers, transports, DNS resolvers, TLS providers, security-context factories and
authenticators are `Curl.Engine.UnitLibrary`'s `EngineComposition`, which it calls (BL-2289),
handing it `Libcurl`'s `CurlEasyErrorText.Of` for the DoH resolver's error text. Where this file names an
`EngineComposition` member, that member is engine code described here for the runner's sake;
`Transfer/Engine/Curl.Engine.UnitLibrary/Internals.md` owns it. `Curl.Core.UnitLibrary` dispatches through the `IProtocolHandler` instances it is
given and must never reference a protocol library directly.

`CurlComposition` calls `EngineComposition`'s factories for the transports, TLS providers and protocol handlers; what they build and how they wire it is described in `Transfer/Engine/Curl.Engine.UnitLibrary/Internals.md`.

`EasyOptionsFromCommandLine` is the curl tool's `config2setopts.c`: it maps one option group's
`CommandLineOptions` onto `Curl.Api.UnitLibrary`'s easy option groups, one method per group, as
curl hands its options to libcurl (ADR-0506). `NetworkOf` builds `EasyNetworkOptions` from the
connection, DNS, socket, timeout, protocol and `--ssl` options; an option left out keeps libcurl's
default, and where its mapping differs from the `CURLOPT_*` lines `--libcurl` writes, the command
line's behaviour wins (ADR-0513). `TlsOf` builds `EasyTlsOptions` from the origin's, the HTTPS proxy's and
DoH's TLS options, splitting `-E` with `Curl.Networking`'s `ClientCertificateArgument` (ADR-0514).
`ProxyOf` builds `EasyProxyOptions` from the proxy, pre-proxy, `--noproxy`, tunnel, proxy-header,
SOCKS5 and HAProxy options; the proxy environment variables stay the engine's (ADR-0515).
`AuthenticationOf` builds `EasyAuthenticationOptions` from the credential, netrc, method, SASL,
GSS-API, AWS SigV4, redirect-trust and `--httpsig-*` options (ADR-0516).
`HttpOf` builds `EasyHttpOptions` from the header, `--json`, user-agent, referer, encoding, redirect,
`-d` body, `-F`/`--form-string` parts (`MimePost`, ADR-0531), HTTP version, cookie, alt-svc, HSTS and
`--no-alpn` options; `-X` and `-I` are left to other groups (ADR-0527). The runner reads `MimePost`
for each transfer's form body (BL-2344).
`BehaviourOf` builds `EasyBehaviourOptions` from `-v`/`--trace*`, `-i`/`-I`, `-s`/`--no-progress-meter`,
`-f` and `--create-file-mode`; `TransferOf` builds `EasyTransferOptions` from `-r`, `-C`, `-X`, `-R`,
`-l`, `-I`, `--max-filesize`, `-z`, `-B`, `--crlf`, `-Y`/`-y`, `--limit-rate` and `-m`, and
`UploadTransferOf` adds one transfer's `-T` upload and its size; `-C -` stays per transfer (ADR-0528).
`ProtocolOf` builds `EasyProtocolOptions` from the FTP (`-P`, `-Q` split by its `+`/`-` prefix, `-a`,
`--ftp-*`, `--disable-epsv`/`--disable-eprt`), SSH (`--key`, `--pubkey`, `--hostpub*`, `--knownhosts`,
`--compressed-ssh`), mail, TFTP and `-t` options; RTSP and WebSocket keep libcurl's defaults, and the
known-hosts file found without `--knownhosts` stays per transfer (ADR-0529).
`NetworkOf` is read by the engine's connection factories (BL-2323); the others are not read yet:
BL-2324, BL-2325, BL-2338 and BL-2348 hand their records to the engine's classes. `BehaviourOf` and `TransferOf` are read by `TransferContextFactory`, `HttpRequestOptionsMapping`, `MailRequestOptionsMapping`, the performer's watchdog starts and `TransferTimers`; the runner adds each transfer's `-T` upload, resuming from -1 under `-C -` (`TransferOptionsOf`, BL-2347, ADR-0534). `HttpOf` is also read by `HttpRequestOptionsMapping`, `RedirectPolicyMapping` and `TransferContextFactory` (BL-2345, ADR-0532), by the transport, TCP connector and pooling connector factories for the HTTP version (BL-2350), and by `CookieEngine`, `AltSvcTransferCache`, `HstsCacheFile` and the performer's cookie, HSTS and alt-svc steps (BL-2346, ADR-0533).

`CurlCommandRunner` is one `partial` class, one `CurlCommandRunner.<Concern>.cs` file per concern
of a run, each opening with a `//` comment saying what it holds; a method this file names as the
runner's is in one of them. `CurlCommandRunner.cs` keeps the constructor, the state more than one
part uses and the run's own stages. Put new behaviour in the part for its concern, or in a new part,
so `touches` names only that file. Keep a `static readonly` field that another static initialiser
reads in the same file as that initialiser, as their order across files is not defined (ADR-1504,
BL-6149).

`Program.Main` only opens the standard streams, builds the composition and hands the
arguments to `CurlCommandRunner`, which parses them, runs each URL and prints curl's
`curl: (N) <message>` lines, each transfer's message cut to curl's 255-byte error buffer by
`Curl.Engine`'s `CurlErrorBuffer` (a bad glob's lines are not cut; ADR-0072, BL-380). The parse reads the default config file first, where
`DefaultConfigFileSearch.ForProcess` finds it (the composition passes it; a runner given none
reads no `.curlrc`, which keeps tests off the real home directory), unless the first argument
starts with `-q` or is `--disable`; `-K` files apply where they stand. Both are read through
the injected `IDataFileReader`. Under `-v` or a `--trace` option an accepted command line then
prints `Note: Read config file from '<path>'`, wrapped as a warning is and hidden by
`-s` as every `Note: ` line is (`ToolNotes`, curl 8.22.0, BL-2173; BL-243; the refused-command-line cases are BL-352). `-o` files open on the first write through
`DeferredOutputFileStream`, which is how curl's exit 23 message comes out right. The
parser's warning lines are written to standard error before anything else.
Every `Warning: ` line is wrapped by `WarningLineWrapper` as curl's `warnf` wraps it, at the
width `TerminalColumns` resolves (`COLUMNS` from 21 to 10000, else the standard-error
console on Windows or the standard-input terminal elsewhere, `ioctl(TIOCGWINSZ)` through
`NativeTerminalWindowSize`, else 79).
On Windows each `-o` name is first rewritten by `Curl.Core`'s `WindowsOutputFileNameSanitizer`
(`"*<>?|` and control characters become `_`, as curl 8.21.0 does; not under `-g`, see below),
and that name is the one opened, sized for `-C -` and named in every message.

Before its transfers, each command-line URL is expanded as a glob by `Curl.Core`'s `UrlGlob`
(`{a,b}`, `[1-3]`, ...; under `-g` the URL is taken as written), and every URL it expands to is
one transfer, a `UrlTransfer`: all of them share the command-line URL's output entry, `-T` file
and `%{urlnum}`, while `%{xfer_id}` counts transfers across the run. Each `#N` in the `-o` name
takes glob N's value and, on Windows and not under `-g`, the result is sanitized
(`UrlGlobMatch.ResolveOutputFileName`); a `-D` file is truncated by its option group's first
transfer and appended to by every later one of the group, even of the same glob. A URL that is not a well-formed glob
prints curl's `curl: (3) bad range in position N:` lines (not under `-s`) and ends the run with
exit 3. An `ipfs://` or `ipns://` URL, with its `-T` file's name appended first when its path
names no file (as curl 8.24.0, BL-7019), is then rewritten by `IpfsGatewayRewriter` from
`--ipfs-gateway`, `IPFS_GATEWAY` or the gateway file (read through the runner's data-file
reader; the environment comes from the runner's `readEnvironmentVariable`, the process's in
production and none in tests unless given), and `%{url}` prints the gateway URL; one that
cannot be rewritten prints `curl: <message>` and the try-help line even under `-s`, has
`%{xfer_id}` and `%{conn_id}` `-1`, and ends the run with exit 37 or 3. Before that, `-O` or
`--remote-name-all` on an IPFS URL with no `-o` name is refused as curl 8.21.0 refuses it,
gateway or not: `curl: Failed to extract a filename from the URL to use for storage` and
`curl: (1) Unsupported protocol` (neither under `-s` alone), `%{xfer_id}` and `%{conn_id}`
`-1`, exit 1, and the run ends (BL-372 Notes). A URL still without a
scheme gets the one `UrlSchemeGuesser` guesses (`http`, or `ftp` for `ftp.` and so on), which
`%{url_effective}` shows while `%{url}` keeps the URL as typed - unless `-G` or `--url-query` appends a query, when `%{url}` and `%{url.*}` read the URL with it, normalised as `%{url_effective}` is, still without a guessed scheme (CGR-089, BL-3618). A `-T` file name appended to a URL whose path names no file makes `%{url}` the rewritten URL, normalised, also without a guessed scheme (curl 8.24.0: `-T f 127.0.0.1:1/` prints `127.0.0.1:1/f`; BL-4796, BL-7685). Appending the name also upper-cases the hex digits of the path's own percent-escapes (BL-7686). A transfer never performed (a `-T` or `-F` file that cannot be opened, a `-C` refusal, `--skip-existing`, a setup abandoned under `-Z`) prints an empty `%{url_effective}` and `%{urle.*}` when its URL was typed without a scheme (curl 8.24.0, BL-7687). Measured on curl 8.21.0
(BL-240 Notes). A URL the `-G` / `--url-query` query cannot be set on (`curl: (3) Could not parse the URL,
failed to set query`, not under `-s` alone) and one the `-T` file name cannot be appended to, `http://` without a host included, end the run
with exit 3; in a `-Z` run's first batch either one, a URL `-O` can take no name from, or a malformed `--interface` or `--ech` starts none of its transfers, and only those held so far are reported (STD-532, BL-7004, BL-7529). A query, even an
empty one, on a URL written with a scheme neither the URL API nor the dispatcher knows fails the same way with the
`(1)` line and exit 1, whatever else the URL holds; on Windows a one-letter scheme is a drive, so not one (BL-7268).
`%{url_effective}` prints the URL `Curl.Engine`'s `UrlEffective` rebuilds: the scheme in
lower case, the user info and host name as typed, an IP address and the port as curl 8.22.0
holds them (`0x7f.1:09` prints `127.0.0.1:9`, an empty port is dropped), and the path as curl
sends it - `/` when empty, dot segments removed unless `--path-as-is` - before the query and
fragment; a URL curl rejects prints as it was given, before a scheme was guessed for it, and a
URL starting with `/` gets no guessed scheme, so it is rejected with `No host present`
(BL-371, BL-444 and BL-3173 Notes).

Before each transfer connects, `--etag-compare` reads its file through the `IFileSystem` (every CR
and LF dropped; `""` for an empty file, and for a missing one after `Warning: Failed to open <file>: <reason>`;
no line for a file that holds line ends alone, BL-7194)
and adds an `If-None-Match` line to its option group, sent after every `-H` and `--json` header;
the lines pile up, one per transfer of the group, as curl's do (under `-Z` each transfer of the
first batch sets both ETag files up as it is held, so an abandoned one has its line in the
`--libcurl` source, BL-6143). `--etag-save` then creates its
file for appending (kept as it is) or chooses standard output for `-`; `EtagSaveStream` watches the
header lines and keeps the value of the last `ETag` of a 200-399 response; the runner writes it (`SaveKeptEtagAsync`) only once the transfer succeeded, after its output file closed, replacing the file (one that cannot be opened truncated is opened for appending and emptied, BL-7175) (or to standard output, after the body), and drops it at each attempt (curl 8.24.0, BL-6776). A save file
that cannot be created skips the transfer - no report, no `-w` - and a run whose every transfer was
skipped ends with `curl: no transfer performed` and exit 26 (BL-619 Notes), or, under `-Z`, with no
line of its own and exit 0 (BL-6156). The skipped URL is left
for the next `--next` group, which transfers it, with its own options and that URL's output entry, `-T`
file and `%{urlnum}`, in place of its own URLs; the skipped transfer takes no `%{xfer_id}`, and under
`-Z` each transfer's ETag files are set up before it starts, so a skipped one never does (ADR-1509,
BL-6144), and past the first batch as soon as the one before it is added, which is performed only then
when `--etag-save` is in its group or a later one (ADR-1518, BL-6166); such a transfer also reports only in its turn, one ended
transfer each time the run waits for one to end, as curl handles them (ADR-1522, BL-6176). Without `-Z`, when the skipped URL globs to several URLs, that group and each later one then
get a transfer with no URL (exit 3, `CurlCommandRunner.NoUrlTransfers.cs`) and the run ends (BL-6162); under `-Z` those transfers are all set up at once, then take slots and fail with `No URL set` in completion order (BL-6172). On Windows a save file naming the file a `--stderr` holds open is such a file, as curl's Schannel build cannot open it again (ADR-1221, BL-4644).

Under `--alt-svc <file>` each `http` or `https` transfer gets its own `Curl.Engine` `AltSvcTransferCache` (an
`AltSvcCache` from `Curl.Core`, ADR-0175), as curl gives each transfer's handle one: the file is read
just after the `-b` files, a missing one as empty, and written back after the `-c` jar, created if
missing and silently left alone if it cannot be written; no other scheme reads or writes it, and
`--alt-svc ""` does neither. `Curl.Engine`'s `TransferContextFactory` puts it on `HttpRequestOptions.AltSvcStore`, so
the HTTP handler learns each `Alt-Svc` header of an `https` response and prints `* Added alt-svc`,
and `AltSvcTransferCache.ApplyTo` sets `AltSvcRoute` and `Version` for an `https` origin, unless a
`--connect-to` mapping matches it: the version option decides which `h1`, `h2` and `h3` entries apply,
as curl.se's build looks them up; an entry for another host or port is dialled (with `Alt-Used`), an
`h3` one over HTTP/3 alone, an `h1` or `h2` one over TCP with ALPN choosing; an `h3` entry naming the
origin itself makes a transfer without a version option race HTTP/3 against TCP. `RedirectFollower`
calls `ApplyTo` again for each hop. Measured (ADR-0214, BL-623 Notes; ADR-0226, BL-733 Notes).
The HTTP handler hands the cache every `Alt-Svc` header, `http` or `https`, and the cache decides: behind
`CreateRunner(honoursAltSvcHttpVariable: true)` a set `CURL_ALTSVC_HTTP` makes it learn and look up a plain
`http` origin as an `https` one (`AltSvcTransferCache.OpenAsync`'s `usesOverHttp`), as curl's debug build
does; the shipped `curl` never turns it on (ADR-0497, BL-2263).

The run holds one HSTS cache, `Curl.Core`'s `HstsTransferPolicy`, shared by every transfer of every
group with or without `--hsts`. Under `--hsts <file>` each transfer reads the file (`Curl.Engine`'s `HstsCacheFile`)
just before it connects, a missing one as empty, and writes the cache back after the `--alt-svc`
file, whatever the outcome (but for the setup failures listed under `-c` below); one that cannot be written is left alone, and `--hsts ""` does neither.
An `http` URL whose host the cache knows is switched to `https` (the scheme only; an explicit port
stays), `-v` printing `* Switched from HTTP to HTTPS due to HSTS => <url>`; `RedirectFollower` learns
every hop's `https` `Strict-Transport-Security` and switches a known `http` redirect target the same
way before `--proto-redir` checks it. Measured on curl 8.21.0 (ADR-0218, BL-621 Notes). Behind the harness seam `CreateRunner(honoursHstsTimeVariable: true)`, a `CURL_TIME` of whole seconds fixes that cache's clock (`Curl.Engine`'s `FixedWallClock` and `ClockOverridingHstsStore`), as curl's debug build does; the shipped `curl` never turns it on (ADR-0493, BL-2234). Behind `CreateRunner(honoursHstsHttpVariable: true)` a set `CURL_HSTS_HTTP` makes the cache learn `Strict-Transport-Security` over plain `http` too (`HstsTransferPolicy`'s `learnsOverHttp`), as curl's debug build does; the HTTP handler hands the store every such header and the store decides (ADR-0494, BL-2250).

Each URL's output comes from `CommandLineOptions.UrlOutputs`: an `-o` name, or for `-O` /
`--remote-name-all` the name `RemoteFileName` takes from the URL path (last non-empty
segment, still percent-encoded, after the `.` and `..` segments `--path-as-is` leaves are
resolved, `%2e` counted as a dot, as curl's `dedotdotify` does (CGR-063, BL-3592), and then
the part after its last backslash, so `/a\b.txt` names `b.txt` (CGR-064, BL-3593); none gives `curl_response` and curl's
`Warning: No remote filename` line unless `-s`). On Windows a remote name also goes through
`WindowsOutputFileNameSanitizer.SanitizeRemoteName` (`:` becomes `_`, DOS device names are
renamed). `--output-dir` is put in front of either with `/`, as typed. `--create-dirs` makes
each leading directory through `IOutputPaths` (`PhysicalOutputPaths` in production) before the
transfer; one that cannot be made prints `curl: Error creating directory <dir>`, or curl's own
message for `ENAMETOOLONG`, `EROFS`, `ENOSPC` or `EDQUOT` (`DirectoryCreationFailure`), and stops
the run with exit 23; an `EACCES` or `EEXIST` directory is passed over so the next is tried, as
curl's `create_dir_hierarchy` does (BL-1433). Under `-J` a remote-named file's header output goes through
`RemoteHeaderNameStream`, which opens the file under the first `Content-Disposition`
`filename=` (`ContentDispositionFileName`) of a 2xx or 3xx response before the lines go on; a
name already taken is refused with `File exists` and exit 23. Measured on curl 8.21.0
(BL-239 Notes). With or without `-L`, until a `Content-Disposition` names it, each 3xx response's
`Location` renames the not yet opened file after the last path segment of the URL it points
at (`RedirectLocationFileName`, its bytes read as UTF-8 as a `Content-Disposition` name's are, and either name on Windows in the ANSI code page when it is not valid UTF-8, `WindowsAnsiCodePage`, ADR-1850), so `-J -L -O` with no `Content-Disposition` names the file
after the last URL followed, as upstream tests 1642 and 1643 expect (BL-1809). As curl 8.24.0 does (STD-605, BL-7153), such a
name already taken is refused like a `Content-Disposition`'s, a `Location` that names nothing keeps the name, and one
that arrives once the file is open fails with exit 23. The `-i` head lines wait in `DeferredOutputFileStream` until the
body, or the end of an attempt without one (`EndAttemptAsync`), opens the file; a transfer that fails before its body leaves none.

`Curl.Engine`'s `TransferContextFactory` builds each transfer's context from the parsed options; the
context carries the `-r` text as given (`RangeText`, which the HTTP handler sends verbatim)
and its parsed range (`ByteRangeParser`; text that names no range goes to every handler with a `null` range, as
curl 8.21.0 hands it on: FTP and file parse it themselves, SFTP after `STAT`, HTTP, RTSP and
WebSocket send it, the rest, SCP among them, ignore it, BL-386, BL-1322, BL-1396), the `-C` offset and the
`--max-filesize` limit. `-C -` resumes from the size of the URL's `-o` file, and a transfer
that resumes past byte zero opens that file for appending before it starts, as curl does.
Every context also carries `Http`, which `Curl.Engine`'s `HttpRequestOptionsMapping` fills from `-X`,
`--request-target` (sent verbatim as the request-line target), `-H`, `-A`, `-e`, the `-d` family and `--json`: `--json` appends `Content-Type: application/json` and
`Accept: application/json` after the `-H` headers unless a `-H` header already starts with
that name (case-insensitive), and a body is a `BytesBody` sent as
`application/x-www-form-urlencoded` unless `-G` moved it into the query. The runner appends
the `-G` / `--url-query` query with `QueryUrl` before the URL is parsed. `http` and
`https` are served by `HttpProtocolHandler`, registered in `CurlComposition` with a
`RankedHttpAuthenticator` (Basic and Bearer, and Digest with a random client nonce, all in the
platform's credential encoding, and Negotiate), which answers the scheme `-u`, `--basic`, `--digest`,
`--negotiate`, `--anyauth` and `--oauth2-bearer` allow (`HttpRequestOptions.AuthSchemes` and `BearerToken`),
wrapped for the HTTP handler alone in `Curl.Engine`'s `AwsSigV4HttpAuthenticator` (`--aws-sigv4`) and that in its `HttpSignatureHttpAuthenticator` (the `--httpsig-*` options); `Curl.Engine`'s `HttpSignatureSetup` runs their setup checks at each URL. Both are described in `Transfer/Engine/Curl.Engine.UnitLibrary/Internals.md`.
Negotiate's contexts come from `EngineComposition.CreateSecurityContextFactory`, ADR-0142's router:
SSPI on Windows, elsewhere the system GSS-API with the hand-built SPNEGO and Kerberos behind it,
reaching KDCs through `Curl.Networking`'s `KerberosKdcSocketTransport` over the run's connectors
and finding them through `KerberosDnsSrvLookup`. `Curl.Engine`'s `HandBuiltKerberosSources` reads `krb5.conf`
and the credential cache from disk only when a hand-built context first asks, with the `<uid>` of
`/tmp/krb5cc_<uid>` from `Curl.Engine`'s `ProcessUserId` (BL-527, ADR-0176). The same
factory goes to `CreateSaslAuthenticator`, so SMTP, IMAP and POP3 answer SASL `GSSAPI` and `NTLM`
on it (ADR-0184, BL-852). Tests pass their own `ISecurityContextFactory` to `CreateRunner`.
`-0` / `--http1.0` and `--http1.1` set `HttpRequestOptions.Version` (the last one wins, HTTP/1.1
when neither is given), as do `--http3` and `--http3-only`, for which the TCP connector hands
QUIC connects to the group's `QuicDialer` (ADR-0182, BL-732), and `--compressed`, `--tr-encoding`, `--raw` and `--ignore-content-length`
are copied as they are (BL-236); `CurlCommandRunnerTransferEncodingTests` pins each one's request
bytes and output as BL-177, BL-180 and BL-315 measured them.
With `-b` or `-c` the handler also gets the option group's `CookieEngine` (in `Curl.Engine`): one `CookieStore`
shared by every URL of every group (`CurlComposition.SharingRunCookies`), the `-b` files loaded before the first transfer (session cookies dropped under
`-j`, a missing file ignored), the `-b name=value` strings sent after the stored cookies (left out when an `-H` value names
`Cookie`, BL-291) as one string joined as curl's `cookie_setopts` joins them (`;` and a space,
no space before a string starting with a blank; one of 8200 bytes or more fails every transfer
of the group before it connects with exit 100, after `Warning: skipped provided cookie ...`
unless `-s`, BL-1391), and
the `-c` jar written after every `http`/`https` transfer that was performed, after its `-w` output,
whatever its outcome, and after no other scheme's (`-c -` prints it to standard output each time, in the
mode standard output is in). With nothing but `-b` strings, received cookies are not stored,
as curl's cookie engine stays off. Measured on curl 8.21.0 (BL-237 Notes).
A transfer that fails at setup keeps what the jar holds (`CurlCommandRunner.WriteCleanupFilesAsync`,
ADR-1481, BL-6109): one whose `-F` or `-D` file, resumed `-o` file or `--create-dirs` directory
cannot be opened or made, whose URL cannot be parsed (exit 3), or that is refused before its options
are set (a `-T` URL, remote name, IPFS or `--etag-save` directory failure) writes no `-c` jar, no
`--alt-svc` file and no `--hsts` file; one never performed (a `-T` file that cannot be opened, a
refused `--interface`, `--ech`, `--engine` or too-long `-b` string, a `-Z` transfer never started)
or skipped by `--skip-existing` writes no jar but still writes its `--hsts` file. Such an `http`
or `https` transfer reads and writes its `--alt-svc` file too (a `-Z` first batch's abandoned
transfers and a refused `--interface` or `--ech` included, BL-6122), except a `-Z` transfer the
ended run reports without having held it in the first batch, which opens no alt-svc cache.
`-D -` sends the handler's header lines to standard output and `-D %` to standard error, even
under `-s` - the stream the runner was given, or a `--stderr` file, but never standard output
for `--stderr -`, as curl 8.21.0's `freopen`ed C `stderr` does (BL-1815). Off Windows a header line that `-D -` cannot write ends the transfer with exit 23 and `Failure writing output to destination, passed N returned 0`, with no `Failed writing headers` line, whatever the handler made of the failed write (`DumpHeaderOutputStream.FailsAsShortWrite`, curl 8.24.0's OpenSSL build, BL-7621); any other `-D` name is opened
(unsanitized, truncated for the first transfer and appended for the rest) before the transfer,
its leading directories first made under `--create-dirs` as for `-o` (upstream test 3031, BL-1852),
one that cannot be opened truncated (a hidden file on Windows) opens for appending instead (BL-7175),
and one that cannot be opened prints `curl: Failed to open <file>` and stops the run with
exit 23. `-i` and `-I` send the header lines to the body output too (standard output or the
`-o` file); with `-D` as well, `Curl.Engine`'s `HeaderLineTeeStream` writes each line to the `-D` output and
then the body output before the next, so `-i -D -` prints every header line twice in a row,
as curl 8.21.0 does. When standard output is a terminal that renders bold (`terminalRendersStyles`:
true off Windows, and on Windows once `StandardOutputVirtualTerminal` has turned on
virtual-terminal processing, the mode put back when the run ends) and `--styled-output` is on,
the `-i`/`-I` lines of an `http`, `https`, `rtsp` or `file` transfer writing to standard output
go through `Curl.Output`'s `StyledHeaderStream`; the `-D` copy and an `-o` file never do
(ADR-0246, BL-736). `-I` also sets the context's `NoBody`, and `-f` / `--fail-with-body`
become `HttpRequestOptions.Fail`. Under `--fail-early` the first failed transfer stops the
run with its own exit code.

A `-d` / `--data*` / `--json` body to be posted (no `-G`) with `-I` (HEAD) or `--no-head` (GET) is
refused at transfer setup, not while parsing, as curl 8.21.0 refuses it in `tool_operate`: after
the parse is accepted and `-V` is handled, and before the group's dispatch is built, `RunAsync` writes
`CommandLineWarning.PostRequestedWithHead` or `PostRequestedWithGet` (nothing under `-s`, even
with `-S`), with no `curl: try` line, and exits 2, whatever order the options came in (BL-255);
in a later option group, once the groups before it have run (BL-509). A URL with a `-T` file whose
`CommandLineOptions.HttpMethodBeforeUpload` is not `None` (a `-d` / `--json` body, `-G`, `-I`,
`--no-head` or `-F`) is refused the same way at that URL, after the URLs before it have run:
`CommandLineWarning.PutRequestedWith`'s line unless `-s`, nothing sent, exit 2 (BL-1683).

The `-:`/`--next` option groups (`CommandLineParseResult.Groups`) run in order, up to and
including the first with an output option left over (ADR-0126, BL-509). Each group's URLs use
that group's options through a `Curl.Engine` `TransferDispatch` the factory builds for the group and the runner
disposes when the group ends. Every group's `PoolingConnector` shares the run's one
`ConnectionCache` (`EngineComposition.CreatePoolingConnector`), keyed on the group's
`Curl.Engine`'s `OptionGroupConnectionSettings`, so a later group reuses an earlier group's connection when their
TLS, proxy TLS and other connection settings are equal - the TLS options only for a target that uses TLS, or an
`ftp://` one of a group asking for TLS, whose kept control connection `AUTH` has secured, so a verifying group never
runs on one a `-k` group opened (BL-7098), and the connection extension's option and value always, so a connection
opened past a tunnel never serves a group that asked for one (ADR-1813) - and the runner closes the cache when the
run ends (ADR-0285, BL-754).
`%{urlnum}` (`UrlTransfer.UrlNumber`), `%{xfer_id}` and `%{conn_id}` count on across groups, the
`-v`/trace output stays open for the whole run, `--fail-early` stops every group, and the exit
code is the last transfer's. Measured on curl 8.21.0 (BL-509 Notes). Under `-w` or `--trace-ids` a
transfer that reuses a pooled connection, in its own group or a later one, takes that connection's
`%{conn_id}` (`ConnectionIdRecordingTransferEvents`), so two URLs on one kept-alive connection print
`[1 0][0 0]` for `[%{num_connects} %{conn_id}]` (BL-1052). Under `--doh-url` a transfer takes its `%{conn_id}` and connection number before the DoH connections that resolve its host take theirs, in both counts (`DohConnectionNumbersOf`, ADR-1463).

Under `-Z` (ADR-0127, BL-519) the same loops start each transfer, in command-line order across the
groups, once fewer than `--parallel-max` are running (`ParallelTransferQueue`), without waiting for
it; each group's dispatch stays open until the run ends. Each transfer keeps its own
`RunningTransferState` (an `AsyncLocal`, set as it starts), and every write to standard output and
standard error goes through one `WriteGate` (`WriteGateStream`), so a body chunk is never split and a
finished transfer's error line and `-w` text are written together, in completion order. `ParallelRun`
holds the exit code - the first failure's in completion order, not the last's - and, under
`--fail-early`, cancels the running transfers through the context's token about a second after the first failure,
each through its own `ParallelTransferAbort`, which a transfer still in its TCP connect, TLS handshake or SOCKS
handshake (from its `  Trying ` line, `ConnectWatchingTransferEvents`) holds off until it has connected, so one that
fails to connect reports its own result and the others carry on (BL-6167, ADR-1517). One whose connect ends
after that first failure is aborted as it connects, before it sends its request, and reported at once; so that
this also happens in the first batch, its transfers with no URL, in a `--fail-early` group, are started first
when the batch is within `--parallel-max`, and a first-batch transfer sets standard output to binary as it is
set up (BL-6182, ADR-1525), and so is one whose URL curl rejects (BL-6187, ADR-1527); it prints `%{num_connects}` 1 (BL-6186). An aborted one ends with
`curl: (42) Transfer aborted due to critical error in another transfer`; those aborted together are
reported, in command-line order among them, once every transfer the abort has reached has ended, so ahead of
a connecting one that ends later (BL-6175, ADR-1519). The first `--parallel-max` transfers all start, even
when one fails at once before the later ones have started, as curl adds them all before it performs any
(BL-6180, ADR-1524). curl sets up only one
transfer past `--parallel-max`: that one is not started, ends with the first failure's code and
`CurlEasyErrorText`'s text, is reported at the end of the run, prints `%{xfer_id}` and `%{conn_id}` `-1`, no
scheme or `Referer` and `%{url_effective}` as given (empty when the URL was typed without a scheme), and no later URL is set up or reported. Transfers waiting
for the failed one's host still connect, in URL order, and report their own result unless the abort
comes first (BL-6163, ADR-1515). A transfer that sends a follow-up request, answering a challenge or following
a redirect, stops the queue holding transfers for their host's first to end once that request is sent
(`FollowUpRequestReportingTransferEvents`, `ParallelHostQueue.NoteFollowUpRequestSent`), so they open
connections of their own beside its busy one, as curl 8.24.0 does (BL-7642, ADR-2045). A result that ends a serial run without
`--fail-early` (a bad glob, a `-T` or `-D` file that cannot be opened) stops further starts and lets
the running transfers finish. As curl 8.22.0 sets up `--parallel-max` plus one transfers before it
performs any, `ParallelRun` holds that first batch unstarted, opening each `-D` file, making each
`--create-dirs` output directory, building each `-F` form and then opening each `-T` file as it is held (a `-D` file is created,
or truncated for its group's first transfer, then; a seekable one is closed again for its transfer to
reopen, and one that cannot be sought, as a named pipe cannot, is kept open for the transfer, so its
reader is not ended, and closed at the run's end if no transfer took it, BL-6159; a `-T` file is likewise
closed again for its transfer to reopen when seekable, and otherwise opened once and kept for it, so its
writer is not ended, BL-6173; each `-F` form is built too, and closed again for its transfer to build when
it can be sought, while one that cannot be sought, as one holding a named pipe cannot, is kept for the first
transfer of its group that sends it, BL-6179, ADR-1521); a
setup failure among them abandons the batch, nothing starts and each held transfer is reported with
the failure's code (a `-T` failure of the extra transfer past `--parallel-max` starts the others, a
`-D` or directory failure of it does not, and the `--libcurl` source holds nothing of a `-D` or
directory failing one, BL-6145, BL-6158),
while a URL past it that is not a well-formed glob is taken as written and the run
carries on with the glob's exit code (CGR-170, ADR-0954). A `telnet` transfer holds back every later
start until its session ends, as curl runs the whole session inside one call of its loop (ADR-1420);
when that session fails fatally in the first batch, a lone transfer waiting within `--parallel-max` is
performed and reported as exit 42, two or more are reported as 42 unstarted, those past the limit get
the session's code, and nothing past the batch starts (ADR-1444). A first-batch transfer set up to fail
fatally (an `rtsp` `Session` `-H` header, exit 43, or an unknown `telnet` `-t` option, exit 48) meets that
failure only once connected, so the whole batch is noted in the `--libcurl` source in set-up order and that
transfer is performed before the others: failing fatally, it is reported first, those within
`--parallel-max` as 42 and the one past it with its failure; ending any other way, as on a refused
connection (7), the others run (`FatalSetupCandidate`, ADR-1510). Each transfer also writes standard output through a
`StandardOutputFailureDeferringStream` of its own (`RunningTransferState.StandardOutput`), so a write
failure ends only the transfer whose write failed with exit 23, and the others' bodies and `-w` text
still reach standard output (BL-773). Without `-Z` nothing changes: every transfer shares the run's one.

Under `-Z` no transfer draws its own meter or `-#` bar: `ParallelRun`'s `ParallelProgressMeter` draws
curl 8.21.0's combined meter to standard error (ADR-0155, BL-521). Its header line and status lines
come from `Curl.Output`'s `ParallelProgressMeterText`, drawn when a handler reports bytes (each
transfer's `TransferProgressRecorder` passes them to its `ParallelTransferProgress`), when a transfer
ends, when the runner has started every transfer it can, and after a second without a draw. A line
is drawn only if more than 500 ms have passed since the last, and none while a transfer given
`--interface` is not yet past connect (`ParallelTransferProgress.HoldsTheLoop`), as curl's loop is
blocked by the bind; so a failed bind prints its `curl: (45)` line before the meter (AF-0237,
ADR-0661). The final line and its line ending
come once the run's reports are written. A run that started no transfer (a bad glob or a refused
`-T` upload came first) draws no meter at all, as curl 8.21.0 draws none (BL-1683). `-s` and `--no-progress-meter` in the first option group
hide the meter, and `-#` is ignored, as in curl. So under `-Z` no transfer ever holds the `-v`
`HoldableStream` below: a transfer the handler reported done never delays the `-v` lines of the
transfers running beside it (BL-773).

The Nth `-T` / `--upload-file` value uploads to the Nth URL (ADR-0051). Its URL is resolved
by `UploadTransferUrl` before anything else of that transfer: one it cannot parse is exit 3
with no warning lines. The `-T` file is opened through the runner's `IFileSystem` after the
before-transfer warning lines and becomes the context's `Upload`. Under a `--trace` option the first
URL's `-T` file is also opened before the trace file: a seekable one is sized and closed again
(ADR-1175), and one that cannot be sought, as a named pipe cannot, is kept open for its transfer, so it
is opened once, and closed at the run's end if no transfer took it (BL-6183). The first URL's `-F` files are
handled the same way: one that cannot be sought is kept open for the first form build that reads it, under `-Z`
or not, and closed at the run's end if no build took it (BL-6184, ADR-1523). One that cannot be opened
prints `curl: cannot open '<file>'` and the try-help line even under `-s`, is exit 26, and
stops the run, a `-T` glob match as much as a lone file. When the run's previous transfer
failed, it reports that transfer's code instead, with the text `CurlEasyErrorText` gives it
(`curl: (7) Could not connect to server`), as curl 8.21.0 does (BL-440 Notes). `-T -` and `-T .` upload standard input; under `--proxy-anyauth`, or more than one origin auth scheme
(`--anyauth`, `--basic --digest`), such a transfer first prints `StandardInputAnyAuthUploadWarning`
unless `-s`, as curl 8.21.0 does (upstream test1072, BL-2088). `%{url_effective}` prints the
resolved URL.

Each transfer's proxy is chosen by `Curl.Engine`'s `TransferProxySelection`, after the URL, range and `-F`
body are checked: `Curl.Core`'s `ProxySelector` (held by `Curl.Engine`'s `TransferDispatch`, reading the
process's proxy environment variables in production and none in tests unless given) picks it
from `-x` or a `--socks` option, `--noproxy` and the variables; `-U` replaces its credential;
it goes into `HttpRequestOptions.ForwardProxy` with `-p` as `ProxyTunnel`. The extension transfer hooks' own
requests (OAuth 2.0 token endpoint, OTLP collector) get their proxy the same way, by the endpoint's own URL:
`CurlComposition.EndpointProxySelectorOf` lends them that choice as `TransferHookServices.EndpointProxySelector`,
over the run's `ProxySelector` (EXT-220, ADR-1662). A CONNECT tunnel
authenticates with the scheme `--proxy-basic`, `--proxy-digest`, `--proxy-ntlm`, `--proxy-negotiate` and `--proxy-anyauth` pick,
through the same `RankedHttpAuthenticator` the origin uses (`CreateProxyTunnelOptions`, ADR-0186), its contexts from ADR-0142's router through `Curl.Engine`'s `LateBoundSecurityContextFactory` bound once the connectors exist (ADR-0270),
and a forward proxy's `407` is answered with the same pick, which `CreateProtocolHandlers` hands
the HTTP handler (ADR-0239). curl 8.24.0 dropped NTLM, so unless the run reads the command line as an NTLM build (`parsesAsNtlmBuild`, off by default; `CommandLineOptions.ActsAsNtlmBuild`), `--ntlm`, `--proxy-ntlm` and `--no-proxy-ntlm` are refused with exit 2 and `--anyauth` and `--proxy-anyauth` carry no `CURLAUTH_NTLM` (`EasyOptionsFromCommandLine.MethodsOf` and `ProxyAuthSchemesOf`; `Libcurl`'s `EasyAuthenticationOptionSetters.NtlmIsBuiltIn` drops the bit from `CURLOPT_HTTPAUTH` and `CURLOPT_PROXYAUTH` the same way, ADR-1641, BL-6742). The hand-built NTLM exchange stays for the NTLM extension (BL-6744). A transfer whose URL is of one of curl's schemes other than `http` and
`https` has `ToolConnectHeaderRule` mark its proxy, redirect hops' proxies included, so its `CONNECT`
carries no `--proxy-header` line (ADR-1511, BL-6154). Under
`--unix-socket` or `--abstract-unix-socket` no proxy is chosen or even parsed, and the group's
`TcpConnector` dials that socket (`EngineComposition.UnixSocketOf`), as curl 8.21.0 does (ADR-0149, BL-507).
With `--preproxy` (ADR-0273, BL-614) the environment is not read: `--noproxy` drops both proxies, an
HTTP pre-proxy or a SOCKS `-x` beside one is exit 5, a lone pre-proxy is the transfer's SOCKS proxy,
and an HTTP `-x` is reached through the pre-proxy the group's `TcpConnector` gets from
`EngineComposition.PreProxyOf`. The `--socks5-*` options reach the same connector through
`Curl.Engine`'s `Socks5AuthenticationMapping`, with the tunnel's `LateBoundSecurityContextFactory` for GSS-API
(ADR-0276, BL-615). Proxy text curl
cannot use ends the transfer with the selector's exit 5 or 7. A SOCKS proxy, or an HTTPS
proxy, reaches the connector, which opens the tunnel (`SocksProxyTunnel.OpenAsync` in
`TcpConnector`; ADR-0053, BL-328); `dict`, `gopher` and `https` URLs carry such a proxy there
too (BL-330). Redirect hops keep the first URL's proxy (BL-329). Measured on curl 8.21.0 (BL-238 Notes).

The runner asks `Curl.Engine`'s `TransferCredentialLookup` for the transfer's credentials, once per URL, and keeps them as the running transfer's `LookedUpCredentials`, which `TransferContextFactory` puts on every attempt's context in place of `-u`'s; `RedirectFollower` gets `TransferCredentialLookup.ForRedirectHops` for each hop. The lookup's rules (URL credentials, netrc) are in `Transfer/Engine/Curl.Engine.UnitLibrary/Internals.md`.
An `ftp` or `ftps` URL is claimed by `Curl.Engine`'s `RoutingFtpProtocolHandler`, which hands an `ftp` one to
the HTTP handler when its proxy is `Http`, `Http10` or `Https` and `-p` is not given, so it is forwarded
to the proxy as `GET ftp://host/path` with `Host: host:21` (ADR-0056, rule 3; BL-344); any
other transfer, `ftps` through an HTTP proxy included (curl 8.21.0 tunnels it with
`CONNECT host:990`, BL-458), goes to `FtpProtocolHandler` over the pooling connector
(ADR-0323, BL-434), its passive data connections over `EngineComposition.FtpDataConnectorOf`'s
`PoolingConnector.Over(TcpConnector.ForFtpDataConnections())`, which holds a dial to no limit of its
own - unless a connection extension replaces curl's connector, which then opens them too (ADR-1815) - (the FTP handler applies `--connect-timeout`, ADR-1738) and `--connect-to` maps to its host only, keeping the reply's port (BL-1976, BL-2042). `EngineComposition.CreateFtpProtocolHandler` builds it with a
`TcpConnectionListener` for `-P`, the run's TLS provider and DNS resolver, and a
`SystemNetworkInterfaceLookup` (ADR-0102, ADR-0108, ADR-0110), and `Curl.Engine`'s `TransferContextFactory`
copies `-P`, `--disable-eprt`, `--ssl`/`--ssl-reqd` and `--ftp-ssl-control` into the context.

Every transfer goes through `Curl.Core`'s `RedirectFollower`. `-L` becomes
`HttpRequestOptions.FollowRedirects` - except for an `ftp` URL, as curl sets `CURLOPT_FOLLOWLOCATION` by the URL's
scheme (`EngineTransferSettings.IgnoresFollowLocation`, ADR-1500; the encodings, ADR-1502, and the HTTP version,
`--proxy-header`, `--http0.9` and the `--aws-sigv4` value, ADR-1506, are left out for it the same way) - and `Curl.Engine`'s `RedirectPolicyMapping` turns `--max-redirs`,
`--post301`/`--post302`/`--post303` and `--location-trusted` into its `RedirectPolicy`; `--follow`
follows as `-L` does but drops a `-X` method whenever a redirect switches the request to GET
(`RedirectPolicy.DropsCustomMethodOnSwitchToGet`, BL-627). Every
hop writes to the same body and header outputs, so `-L -i` prints every response's head and
only the last body, and one redirect past `--max-redirs` exits 47 with
`curl: (47) Maximum (N) redirects followed`, as measured on curl 8.21.0 (BL-234).

Each attempt `--retry` runs again is a transfer of its own, as in curl 8.21.0: it takes the next
`%{xfer_id}` (`RunningTransferState.RetryTransferId`) and a new `%{conn_id}`, unless an `http` or
`https` attempt reports it opened no connection, when it keeps the retried attempt's; so 503, 503,
200 prints `2 2` on closed connections and `2 0` on one kept alive, and the next URL counts on from
there (BL-799). The `--trace-ids` markers carry the running attempt's `xfer_id`. A transfer refused before it has a
connection - its URL, a `--resolve` entry, its proxy or its credentials - is retried by `RetryRefusalAsync` and takes no
`%{conn_id}`; one the tool refuses at set-up (`SetUpRefusals`) is not retried and has no `%{xfer_id}` either (ADR-2010). A retried attempt
whose `-o` file could not be opened is reported for itself (`DeferredOutputFileStream.SettleRetriedAttempt`):
its `Warning: Failed to open the file` line (wrapped at the terminal width, under `-v` too, BL-7269) and `client returned ERROR on write of N bytes`, before
the retry warning. A `-J` name lasts for the whole transfer (`NamedByContentDisposition`, curl's
`honor_cd_filename`), so a later attempt opens that file at its first body write. Each attempt's
progress meter starts once the retry wait is over (upstream test 3036, BL-1849). The attempt's
`-o` bytes are cut back before the next one, as curl does, unless a `-C -` resume keeps them or the
handler declared them unrepeatable (`UnrepeatableOutput`, `DeferredOutputFileStream.HoldsUnrepeatableBytes`;
ADR-1692): then the next attempt writes after them.

`Curl.Engine`'s `TransferPerformer` is libcurl's half of an attempt, split out of the runner (ADR-0506, BL-2282) and moved to the engine (BL-2291):
it performs one attempt through `RedirectFollower` under the attempt's `-Y`/`-y` and `-m` watchdogs
(started by it on its clock and kept on the transfer's `EngineTransferState`, the engine part `RunningTransferState` derives from), turns a watchdog's cancel into
its exit 28 failure, numbers the run's `%{xfer_id}` and `%{conn_id}` (`TakeNextAttemptIds`,
`KeepRetriedConnectionIdWhenReused`) and keeps the serial attempt start `--rate` measures from.
The `--retry` loop around it (`FollowRetryingAsync`, the retry lines, the `-o` attempt bytes) stays
in the runner, as retrying is the curl tool's work. Every transfer performs its attempts through
the runner's `ICurlEngine` (`curlEngine`; `CreateRunner` passes a `ManagedCurlEngine` with curl's easy
error text, and a runner given none makes one on its clock), wrapped in `ToolCurlEngine`, which holds a
`Libcurl` `CurlLibrary` over it (ADR-0624): one `ToolEasyHandle` per transfer from its `EasyInit`
(`curl_easy_init`), pairing the `CurlEasy` with the engine's internal `IToolEasyTransfer` under it. The
hooks' `Options` get `EasySetoptsFromCommandLine.KeptOnHooks` of `EasyOptionsFromCommandLine.EasyOptionsOf`
(no URL), `CURLOPT_URL` goes through `CurlEasy.SetOption`, and so does every behaviour, transfer (with the
transfer's `-T` upload) and network field off libcurl's default: `EasySetoptsFromCommandLine.Of` gives one
`EasySetopt` per `CURLOPT_*` and `ToolEasyHandle.SetOptions` makes them (BL-2491, ADR-0631), and so does every
TLS (origin, `PROXY_*` twins, then the handle's own), authentication and proxy field
(`EasySetoptsFromCommandLine.TlsAuthenticationProxy.cs`; `CURLOPT_AWS_SIGV4` before `CURLOPT_HTTPAUTH`,
`CURLOPT_HAPROXY_CLIENT_IP` before `CURLOPT_HAPROXYPROTOCOL`, `--ech` as its mode, `pn:` and `ecl:` calls; BL-2492,
ADR-0642), and so does every HTTP and protocol field (`EasySetoptsFromCommandLine.HttpProtocols.cs`; one
`CURLOPT_COOKIEFILE` per `-b` file, `CURLOPT_POSTFIELDS` before `CURLOPT_POSTFIELDSIZE_LARGE`; BL-2493, ADR-0652). The
`-F` form is built by `CurlMimeFromFormBody` as a `curl_mime` tree on the runner's library (`ToolCurlEngine.MimeInit`)
and set last as `CURLOPT_MIMEPOST`; a form with a `@-` or `<-` part or an encoder `curl_mime_encoder` refuses stays
on the hooks whole, as `MimePost`. The hooks keep the callbacks group whole, of the HTTP and protocol groups only
that form, `HttpPost`, `StreamDependency` and `CookieList` (never set by the command line), a `--max-redirs` below -1, an
`--expect100-timeout` that is not whole milliseconds up to `INT_MAX`, a stream weight outside 1 to 256, a
`--tftp-blksize` outside 8 to 65464 and a `--hostpubmd5` that is not 32 characters, and of the other six only `--ip-tos`, `--vlan-priority`
and `--mptcp` (no `CURLOPT_*`), a receive buffer outside 1024 bytes to 10 MB (`--limit-rate` below 1024), a `-y`, `-m`,
`--connect-timeout`, `--happy-eyeballs-timeout-ms` or `--keepalive-time` that is not a whole number of the setter's
unit up to `INT_MAX`, `--engine` (its setter answers `CURLE_NOT_BUILT_IN`; the engine's setup failure prints curl's
text), the engine default, False Start and CA cache timeout, an `--ech` value `CURLOPT_ECH` would ignore, the
TLS-SRP fields, and Curl's `--httpsig-*` options (no `CURLOPT_*`).
A call libcurl refuses (no command line reaches one; the runner's `easySetoptsOf` lets tests pass one) ends the
transfer before any perform with its code and `setopt 0x<option> got bad argument`, and ends the run. Each
attempt, `--retry` attempts included, is one `CurlEasy.PerformAsync`
with the runner's hooks set and its `LastResult` read back (ADR-0552, ADR-0622). A `-Z` attempt goes instead through the run's one
`CurlMulti` (`ToolCurlEngine.MultiInit`, `curl_multi_init`), held by `ParallelTransferMulti` as
`ParallelRun.Transfers` and cleaned up by `ParallelRun.EndAsync`: the attempt adds its handle and calls
`curl_multi_perform` in its own flow, so its transfer starts there, and one loop polls, performs and reads
each `CURLMSG_DONE` with `curl_multi_info_read`, removing the handle and handing the attempt its result; every
call on the multi handle holds one gate, and an attempt about to add wakes the loop's poll. No connection limit
is set on the multi handle, so `ParallelTransferQueue` and `ParallelHostQueue` still decide when a transfer
starts (ADR-0628, BL-2453). `CurlComposition.CreateRunner` builds the engine; a
runner given none makes one on its own clock. Both hand it `Libcurl`'s `CurlEasyErrorText.Of` (`curl_easy_strerror`'s table, BL-2450) for the text its cookie-line failures carry.
It also owns the per-transfer setup libcurl does before it connects (`TransferPerformer.Setup.cs`,
BL-2283): the URL parse and its refusals (`TryParseTransferUrl`, `ReportUrlRejected`,
`ParsedUrlRefusal`), the `--interface` and `--ech` setopt refusals (`RefuseMalformedSetopt`), the
scheme, proxy and credential choice (`TrySelectProxyAndCredentials`), the SSH options and the
known-hosts choice (`ResolveSshOptions`, static: a missing file is no failure, curl 8.23.0 connects first, BL-6267), the `-b` files (`LoadCookieFilesAsync`), the HSTS
upgrade (`SwitchToHttpsForHstsAsync`), the alt-svc cache (`OpenAltSvcCacheAsync`), the setup
failures (`SetupFailureAsync`: the too-long `-b` string, `--engine`), and the `-c` jar, alt-svc and
HSTS write-back libcurl does at cleanup (`WriteCookieJarAltSvcAndHstsFilesAsync`). Its run-ending
failures (the static `InterfaceSetoptFailure` and `EchSetoptFailure`) are
compared by reference in the runner. A step that writes to standard error does it through a
delegate the runner passes (`WriteErrorLineAsync`, its wrapped warning writer), `-c -` prints the
jar to the stream the runner's `jarPrintTarget` gives, and an attempt's body and header bytes go to
the context's `Output` and `HeaderOutput` streams: the performer names none of the runner's standard
streams, `WriteGate`, `WarningLineWrapper` or progress meters, as libcurl writes only through its
write, header and debug callbacks (BL-2284); the runner still
does the curl tool's part: globbing, IPFS, `--etag-*`, output files, upload files, the progress
meter, `-w` and the `curl: (N)` lines.

Under `-Y`/`--speed-limit` or `-y`/`--speed-time` each attempt gets a `Curl.Core`
`LowSpeedWatchdog` on the runner's clock: `Curl.Engine`'s `TransferContextFactory` wraps the output and the
progress sink so it counts the bytes moved, and gives the context its token. An attempt it
cancels after `-y` seconds below `-Y` (30 seconds, or 1 byte per second, when only one is
given) ends with `curl: (28) Operation too slow. Less than N bytes/sec transferred the last T
seconds`, as measured on curl 8.21.0 (ADR-0106, BL-400).

Under a positive `-m`/`--max-time` each attempt also gets a `Curl.Core` `MaxTimeWatchdog` on the
runner's clock (ADR-0117 and its BL-511 amendment): its start becomes the context's
`OperationStarted`, `Curl.Engine`'s `TransferContextFactory` wraps the progress sink so it learns whether the
handler reported the transfer started and how many body bytes it received, and its token also
cancels the context's. An attempt it cancels ends with exit 28 and `Operation timed out after N
milliseconds with M bytes received` (`with M out of T` when the size is known), or `Connection
timed out after N milliseconds` before the handler reported the transfer started; each `--retry`
attempt gets a fresh `-m`. HTTP, TFTP and telnet (`Time-out`) keep their own measured messages.

Under `-R`/`--remote-time` a successful transfer to an `-o` file whose result carries
`SourceLastWriteTimeUtc` stamps the closed file with it through `IFileTimeSetter`
(`PhysicalFileSystem` in production), even when no body was written, as curl does. A
failed stamp prints curl's `Failed to set filetime` warning lines unless `-s`: the Windows
build's `CreateFile failed: GetLastError` form on Windows when the file does not open and its `SetFileTime failed` form when the time is refused once it has (BL-1453), and elsewhere the POSIX build's
`on '<file>': <strerror>`, worded from `utimes`'s errno by `Curl.Engine`'s `CRuntimeErrorNumbers` (BL-1433). On Windows a
time before 1752-09-14T00:00:00Z is first capped to it with `Warning: Capping set filetime to
minimum to avoid overflow` (unless `-s`), as curl 8.21.0 does; off Windows it is set as given
(BL-1392).

Under `--xattr`, just before that stamp, a successful transfer to an `-o`/`-O` file it opened itself
(not one created empty afterwards) gets curl's four extended attributes - `user.creator`,
`user.xdg.referrer.url`, `user.mime_type`, `user.xdg.origin.url` without credentials - from
`OutputFileExtendedAttributes` through the runner's `IExtendedAttributeWriter`. The composition
passes `NativeExtendedAttributeWriter.ForCurrentPlatform()`: libc `setxattr` on Linux and macOS,
`extattr_set_file` on FreeBSD, and on Windows a `Zone.Identifier` stream (`WindowsZoneIdentifierWriter`, ADR-1287). A failure prints
`Warning: Error setting extended attributes on '<file>': <strerror>` unless `-s` (ADR-0320, BL-651).

Under `-v`, `--trace` or `--trace-ascii` every transfer's context carries the run's
`ITransferEvents`, which `TransferEventOutput` opens once the first command-line URL has parsed
as a glob and closes after the last transfer (ADR-0046): `-v` is `Curl.Output`'s
`VerboseTransferEventWriter` on standard error, with no `[N bytes data]` lines when standard
output is a terminal; a trace is its `TraceTransferEventWriter`, stamped under `--trace-time`, into
the named file (`TraceFileOpenedOnFirstWriteStream`: opened and truncated once per run, at the first
trace event, so a run that fails before one leaves no file, except a trace file that is also a `-T`
value, opened up front, ADR-1425), standard output for `-`, standard error for `%`,
and standard error, with no warning, for a file that cannot be opened. On Windows each is text
mode, CR LF. Measured on curl 8.21.0 (BL-242 Notes). A transfer URL curl's parser rejects is
reported to the transfer's events before connecting as the info line `URL rejected: <reason>`,
ahead of its `curl: (3)` (or `(67)`) line, as curl 8.21.0's `failf` does (BL-1332). Under `--trace-ids` (or `-vv`) each transfer
reports through a `TraceIdsTransferEvents` view, so its lines carry `[<xfer>-<conn>] ` after the
stamp, `[<xfer>-x] ` for the `--resolve` and `-b` lines before it connects (ADR-0202, BL-648).
Under `--trace-config read` (or `all`, `-vvv`, `-vvvv`) the runner writes curl's
`[READ] client_reset, clear readers` as each transfer starts, after the `--resolve` lines, and
`ClientReaderResetTraceEvents` writes it again before a finished transfer's `left intact` or
`shutting down connection` line (ADR-0357's BL-1159 amendment) and after each followed redirect's
`Issue another request to this URL` line; `Curl.Engine`'s `CurlTransports.TracesRead` has the HTTP handler write an
HTTP/1.x `-d` or `-T` body's upload reader lines (ADR-0383, BL-1189).
Under `--trace-config multi` (or `network`, `all`, `-vvvv`) the runner writes curl's `[MULTI] [INIT]`
lines up to `[SETUP] -> [CONNECT]` before that, and `MultiStateTraceEvents`, inside the `[READ]` and
`[WRITE]` events, writes each later group of `[MULTI]` lines beside the transfer line curl writes it
next to (ADR-0382, BL-1188). Its poll lines give `timeouts=` and `tinternal=` from `Curl.Engine`'s `TransferTimers`
(a positive `-m` and `--connect-timeout`), and under `--trace-config timer` the response wait's
`[TIMER]` lines (`TransferTimers.WaitLines`) go between its `PERFORMING` poll lines; with the multi
not traced, `ResponseWaitTimerTraceEvents` writes them after `Request completely sent off` (ADR-0401, BL-1258).
The lines are only as complete as what the
handler and connector report (BL-242 Notes name the follow-ups).

`--stderr <file>` replaces the runner's standard error where it stands among the parser's
warning lines, as curl opens the file while parsing: each `StandardErrorRedirect` in
`CommandLineParseResult.StandardErrorRedirects` says how many warning lines came before it, so
those go where standard error went until then and the rest, a refusal's lines, the config-file
note and every later line (`-v`, warnings, `curl: (N)`, the progress meter, `-w %{stderr}`) go to
the file, opened truncated even when nothing is written, or to standard output for
`--stderr -`. A later `--stderr` closes the earlier file and takes over. A file that cannot be
opened prints `Warning: Warning: Failed to open <file>` where standard error goes at that point,
unless `-s` came before the option, and standard error stays put (BL-410, BL-476 Notes).

After each successful transfer, after one `-f` failed with exit 22, after one that failed
once its handler reported it past connect or open (BL-130), and after one that failed in a proxy's
CONNECT tunnel before that (BL-6131), standard error gets curl's progress
meter: `** Resuming transfer from byte position N` when it resumed past byte zero (N is `-1`
for a `-T` upload under `-C -`, whatever the `-o` file holds, BL-416), the two
header lines (`ProgressMeterLines`), the status lines, and one newline - none for a `-T .` upload,
which curl 8.22.0 reads under its own progress callback, so `Curl_pgrsDone` writes none (upstream
test1498, BL-2170), and none for the transfer that failed in the tunnel before it started, whose
`curl: (N)` line follows the zero line directly (ADR-1497). Through a CONNECT tunnel the header
lines and zero row are written as the request is sent, a row a second while the reply is awaited,
and `-#` draws its spinner from there: `ProxyConnectProgressTransferEvents` tells the recorder when a
`CONNECT` request head passes and when reply lines come (ADR-1503, BL-6139). The status lines come
from `TransferProgressRecorder`, the transfer's `ITransferProgress` sink, which draws them on the
runner's `TimeProvider` as curl 8.21.0's `progress_calc` and `progress_meter` do, with the fields
`ProgressMeterFields` formats (`max6out`, `time2str`): the all-zero line when the transfer
starts, a line for a byte report a second or more after the last speed sample, and, when the
handler reported any bytes, three done lines after a success or one more update after a failure.
A handler that reports no bytes, as `file://`'s does not, leaves only the zero line - every byte
curl writes for a `file://` transfer. From the handler's first "transfer started" report the
recorder hands each drawn line to the runner, which writes it (after the header lines the first
time) to standard error synchronously, so a terminal sees it move; the end draws, the newline,
and the whole meter of a transfer never reported started are written after the transfer, so the
bytes are BL-131's (ADR-0099, BL-383). The `-v` and trace output goes through a `HoldableStream`
over standard error, which the recorder holds when the handler reports the transfer done (while
the meter is written live) and the runner releases after the meter's end, so the connection-end
`-v` line follows the meter as in curl 8.21.0 (ADR-0116, BL-411). It is not written under `-s`,
`--no-progress-meter` or `-#`, nor for a body on standard output when that is a terminal.

Under `-#` (and not `-s`, `--no-progress-meter` or a body on a terminal) the recorder passes
every report on to a `ProgressBarRecorder` instead, which draws curl 8.21.0's bar as
`tool_progress_cb` does: `\r`, `#` padded to the width less seven, and ` %5.1f%`, drawn when
the position moves, at most every 100 ms below 100%, with `fly`'s `-=O=-` animation while
the size is unknown. The width is `terminalColumns`, clamped to 20..400; the `-C` offset
counts towards the position and the total. A successful transfer whose handler reported no
bytes gets one last call with its byte count, which is how a `file://` transfer ends on a
full bar. The bar is written after the transfer. Its newline, written when the handler
reported the transfer started, comes after the failure lines and before the `-w` output, as
in curl. No `** Resuming` line is written under `-#` (ADR-0082, BL-132 Notes).

With `-w`, each transfer's template is rendered by `Curl.Output`'s `WriteOutTemplateRenderer`
after its failure lines, after a failure as after a success (a `-D` or resumed `-o` file that
cannot be opened included), with `TransferWriteOutVariables` as its values. One whose `-D` file or its
leading directory cannot be opened prints `%{xfer_id}` and `%{conn_id}` `-1` and no URL, URL part, scheme, `Referer`
or file name; every transfer a file that cannot be opened keeps from being performed (that one, a `-T` one, each other
of an abandoned `-Z` first batch) prints `%{conn_id}` `-1` and no scheme or `Referer`, the others of the batch keeping
their number, URL and `-o` name (BL-6157). The `-Z` first-batch transfer whose `--create-dirs` directory cannot be
made prints `%{xfer_id}` and `%{conn_id}` `-1` and `%{url}` as given, with no `%{url_effective}`,
`%{filename_effective}`, scheme or `Referer`, and reads no `--alt-svc` file (BL-6158). A transfer's libcurl values, `-Z` or not, are its easy handle's
`curl_easy_getinfo` answers, read through `CurlEasy.GetInfo` after its last attempt and before cleanup
(`EasyHandleWriteOutInfo`, kept as `RunningTransferState.EasyWriteOutInfo`) and used when they describe the
reported result (ADR-0628), as they are: the handle answers the runner's own scheme, `Referer`, IDs, verify results
and early data, which the runner hands it on the running transfer (`TransferId`, `RequestUrl`) and through
`EngineToolTransferEvents.TakeConnectionId` (ADR-0654, BL-2495). One that never reached its handle, or a `-Z` one,
gets `WriteOutTransferInfo.FromReport`'s with the runner's values laid over them (`ReportWriteOutInfo`; ADR-0625, BL-2452). Its `%time{format}`
follows the `WriteOutTimeDialect` the runner is given: `CurlComposition.WriteOutTimeDialectFor`
passes `WindowsCRuntime` on Windows and `Glibc` elsewhere (ADR-0078, BL-387). On Windows the
line feeds it writes to standard error, and to standard output while curl's standard output
would still be in text mode, go through `LineFeedToCrLfStream` as CR LF (ADR-0081); `-D -` puts standard output in binary mode for its whole option group, `-B` or not (ADR-0443, BL-1816).
`%output{file}` targets go through the runner's `IWriteOutFileOpener`: `CurlComposition`
passes `DiskWriteOutFileOpener`, which opens each file shared for writing (truncated, or
appended for `%output{>>file}`), in text mode on Windows, and refuses one it cannot open;
a runner given none uses `RefusingWriteOutFileOpener`, which opens none.

A URL with no `-o` writes through `StandardOutputFailureDeferringStream`, and one with `-o` through
`DeferredOutputFileStream`. Both ask `FailedOutputStdioBuffer`, which models curl's 4096-byte stdio
buffer, once the output has failed (ADR-2014, BL-7533): a body that fits the buffer is reported at the end
as `curl: Failed writing body` (for a file `curl: curl: (23) Failed writing body`), exit 23, and one that does
not as the handler's own `(23)` write failure, whose `returned M` is the room the buffer had left. Under `-N` a body
that fits fails too, as `client returned ERROR on write of N bytes`. A `-i` or `-I` header line of an `http`,
`https`, `rtsp` or `file` transfer, which the engine marks with `IncludedHeaderLineStream`, never fails an open output; its loss shows when the
output is closed. A flush that asks for confirmed delivery
(`OutputDeliveryConfirmation`, which `stomp` makes before it acknowledges a message, ADR-1688) is
the exception: there that stream throws once standard output has failed, and
`DeferredOutputFileStream` throws once a flush of the `-o` file has failed.

`Program.Main` opens standard output with `StandardOutputOpener`, not
`System.Console.OpenStandardOutput()`, because the latter hides both failures that
stream models: it returns `Stream.Null` for a closed standard output and reports a write
to a pipe whose reader has gone as a success. A Windows console is still opened the .NET
way; a redirected standard output, and off Windows a terminal too, becomes an unbuffered
`SharedOffsetHandleStream` over the process's own handle (`GetStdHandle` on Windows, descriptor 1
elsewhere), writing at the handle's shared file offset as curl's `fwrite` does, so a file shared with the shell or between standard output and standard error (`> f 2>&1`) gets each write in order (`NativeSharedOffsetWrite`, ADR-0945, BL-3937), and a closed one a `ClosedStandardOutputStream` whose writes throw. Off Windows `StandardErrorOpener` opens
standard error over descriptor 2 the same way: there a write through .NET's console streams,
or a read of `Console.WindowWidth`, writes terminfo's `keypad_xmit` (`ESC[?1h ESC=`) to the
terminal, which curl never writes (CGR-115, ADR-0866).

Standard error is wrapped in `WriteFailureIgnoringStream`, which ignores an
`IOException` from any write, flush or close, as curl ignores a failed `fputs` to `stderr`: with
`2>/dev/full` (ENOSPC) the exit code stays the transfer's (ADR-0815, CGR-008, BL-3537). So are a
`--stderr` file, a `--trace` or `--trace-ascii` file and each `%output{file}` target (through
`WriteFailureIgnoringWriteOutFileOpener`), and a `-D` file's close: on `/dev/full` the first three
leave the exit code alone, and `-D` ends with its `Failed writing headers` line and the handler's
exit 23 rather than the close's exception; a `-c` jar whose close fails is a jar not written
(ADR-0902, CGR-026, BL-3830).

Under `-N` / `--no-buffer` the runner wraps a transfer's body output, standard output or an
`-o` file, in a `FlushEachWriteStream`, which flushes after every write as curl 8.21.0 does;
the bytes are unchanged (BL-491).

Under `--no-clobber` `DeferredOutputFileStream` opens an `-o`, `-O` or `-J` file only when
nothing is there (`FileWriteMode.CreateNew`); a name already taken (an existing file, or off Windows a directory, as curl counts it, STD-535) moves on to `<name>-1.<ext>` (`NoClobberFileName`: the number before the last extension, `<name>.1` when there is none),
`-2` ... `-9999`, the first free one taking the body and `%{filename_effective}`. When none is
free the transfer ends with exit 23 and `client returned ERROR on write of N bytes`, the
warning names the file asked for (`File exists`), and `%{filename_effective}` names it too, as
curl 8.23.0 does (ADR-1529). `--clobber` overwrites even a `-J` name. A resumed (`-C`) file appends
either way (BL-492 Notes).

Under `--skip-existing` a transfer whose `-o` or `-O` file (after `--output-dir` and
`--create-dirs`) is already there, as a file or a directory (`IOutputPaths.Exists`; off Windows a symbolic link is
followed, so a dangling or looping one is not there, BL-7176), is not
performed: no connection, no file opened, no progress meter, exit 0, and `-w` still runs with
`%{http_code}` `000` and `%{filename_effective}` naming the file. Under `-v` or a `--trace`
option, unless `-s`, standard error gets `Note: skips transfer, "<file>" exists locally`,
wrapped as a note is. The check (`ExistingOutputFileToSkip`) comes before libcurl would read the URL, so a URL it
would refuse (port 99999999, a user name under `--disallow-username-in-url`), a malformed `--resolve` entry, a bad
`-x` and a `-T` file that cannot be opened do not fail a skipped transfer (curl 8.24.0, BL-7683);
`%{url_effective}` is empty for a URL that cannot be parsed as typed, one without a scheme included; `%{scheme}` and
`%{referer}` are empty, and `%{method}` is `-X`'s text, else `HEAD` for `-I` and `GET` otherwise, whatever `-d`, `-F`
or `-T` say (curl 8.24.0, BL-7684). What curl's tool does first still fails it: a `-G` or
`--url-query` query that cannot be set, `-O` finding no name, and a `-F` file that cannot be opened. Later URLs
still run (BL-493 Notes). The skipped transfer takes
no `%{xfer_id}`: serially it gives its number back when skipped (BL-7672), and under `-Z` before it
starts (`ReturnTransferIdOfTransferToSkip`, BL-7682), so the transfers that run count from 0 without it.

Under `--remove-on-error` a transfer that fails deletes the output file it opened, through
`IOutputPaths.RemoveFile`, after its failure lines and progress-bar newline and before its
`-w` output; the exit code and message stay the failure's. A file the transfer never opened - a
`-f` failure that wrote no body, a failed connect - is left alone, even one there before. Under
`-v` or a `--trace` option, unless `-s`, standard error gets `Note: Removed output file:
<file>`, wrapped as a note is; a file that cannot be deleted (`NUL` included) gets `Warning:
Failed removing: <file>` unless `-s`. Off Windows a path that is not a regular file
(`/dev/null`, as `NativeRegularFileTest`'s `stat` tells) is not deleted and gets `Warning:
Skipping removal; not a regular file: <file>` unless `-s` (ADR-0332, BL-752 Notes). Messages a handler declared unrepeatable go with the
file (ADR-2028). `--remove-on-error` beside `-C` is refused while parsing,
as in curl 8.21.0 (BL-494 Notes).

A URL paired with `--out-null` (or `--no-out-null`, which curl 8.21.0 treats the same) sends its
body, and any `-i` header lines, to `Stream.Null`: no file is created, even under
`--remote-name-all`, nothing reaches standard output, and `%{filename_effective}` is empty. `-D`
still gets the head, the progress meter is drawn as for a file (even when standard output is a
terminal), and the transfer switches standard output to binary as one to standard output does,
so its `-w` line feeds stay LF on Windows (BL-495 Notes).

Curl's own diagnostic log (ADR-0222, ADR-0236, BL-919) is opened by the runner, not the
composition, because its level and file come from the command line: after an accepted parse, the
`--stderr` redirects and the config-file note, `RunDiagnosticLog` builds `NoDiagnosticLog.Instance`
at `--log-level none` (no file created, no byte changed), otherwise a `Curl.Output`
`DiagnosticLogWriter` over `CurrentStandardErrorWriter` (the runner's standard error at each write, so
it follows `--stderr`) or over the `--log-file`, truncated, UTF-8 without a byte order mark, and
closed when the run ends. Off Windows the `--log-file`, new or existing, is left `0600`
(`OwnerOnlyFile.RestrictToOwner`, ADR-1705). Every line goes through `GatedDiagnosticLog`, which takes the run's
`WriteGate` before the writer's lock. A `--log-file` that cannot be opened prints
`Warning: Failed to open the --log-file <path>`, even under `-s`, and the run carries on without a
log. `Curl.Engine`'s `TransferContextFactory.DiagnosticLog` puts the log on every transfer's context. The runner
logs under `cli` the files the parse tried to read (`RecordingDataFileReader`), the parser's
`Warning: ` lines and the accepted command line, and under `runner` every `Warning: ` line it
prints, each transfer's start and end (`TransferDiagnosticLines`: never a credential, only
`credentials given`), a failing exit code with its `CurlExitCode` name, and the `-Z` scheduler
starting and finishing each transfer.

Where the output is the Windows null device, `--xattr` stores nothing, and `--create-dirs` makes no folder named `NUL`: the device counts as existing, and a folder under it fails as curl's does (STD-561).
