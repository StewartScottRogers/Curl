# ADR-1542: On Windows the command line is read as Unicode and sent as UTF-8, as Windows' own curl does (BL-6384)

- Status: Accepted
- Date: 2026-12-04
- Decision: Decided by Claude under Stewart's delegation (BL-6384, fitness finding STD-286)
- Supersedes: [ADR-0838](ADR-0838-windows-reads-the-command-line-through-the-ansi-code-page.md);
  in part [ADR-0741](ADR-0741-windows-arguments-stay-in-the-ansi-code-page-as-the-mingw-reference-curl-reads-them.md),
  [ADR-0830](ADR-0830-write-out-writes-command-line-text-in-the-ansi-code-page-on-windows.md),
  [ADR-0840](ADR-0840-a-refused-command-line-echoes-argument-text-in-the-ansi-code-page-on-windows.md),
  [ADR-0846](ADR-0846-windows-file-names-from-the-command-line-and-config-files-take-the-ansi-code-page.md),
  [ADR-1360](ADR-1360-xmpp-gets-typed-d-text-as-utf-8.md), and the `Unicode` row of
  [ADR-0021](ADR-0021-v-version-keeps-curls-format-and-lists-only-what-curl-implements.md)'s 2026-10-03 amendment

## Context

ADR-0838 and the decisions around it modelled the Windows reference as the Git for Windows mingw build,
which has an ANSI `argv`: Windows converts the UTF-16 command line to the system ANSI code page with best
fit, so `日本` reaches curl as `??`. ADR-0021's feature audit left `Unicode` out of `-V` because that build
does not print it.

The standing rule is to match the platform's curl, the Schannel build on Windows. Windows' own
`C:\Windows\System32\curl.exe` is that build, and it is a Unicode build. Measured on 2026-12-04 with
`Record-CurlExchange.ps1` against `C:\Windows\System32\curl.exe` 8.23.0 (Git for Windows'
`mingw64\bin\curl.exe` 8.21.0, an ANSI build, prints no `Unicode` in `-V`):

| What | System32 curl 8.23.0 |
| --- | --- |
| `-V` Features | `alt-svc AsynchDNS HSTS HTTPS-proxy IDN IPv6 Kerberos Largefile libz SPNEGO SSL SSPI threadsafe Unicode UnixSockets` |
| `-s -d "v=日本" -H "X-J: 日本" "http://127.0.0.1:P/echo?q=日本"` | query, header and body carry `e6 97 a5 e6 9c ac` |
| `-u é:日` | `Authorization: Basic w6k65pel` (UTF-8) |
| `-o <dir>\日本.txt`, `--create-dirs -o <dir>\日本\語\f.txt` | creates `日本.txt` and `日本\語\f.txt` |
| `--日本` | `curl: option --` `e6 97 a5 e6 9c ac` `: is unknown` on standard error |
| `-H "“x: y"` | warns `The argument '“x: y' starts with a Unicode character` |

So the platform's curl reads its arguments as UTF-16, uses them as UTF-8 everywhere, names files in Unicode,
and behaves on every point above as the Linux and macOS builds do.

## Decision

1. Curl on Windows matches System32 curl: the arguments .NET hands `Main` (already UTF-16) are used as they
   are, with no round trip through the ANSI code page (`AnsiCodePageArguments` is removed).
2. Command-line text goes out as UTF-8 on every platform: `CredentialEncoding.CommandLineText` (which
   replaces `CredentialEncoding.ForPlatform`) is the byte-keeping UTF-8 encoding on Windows too, and the
   parser, the `-w` renderer, the standard-error echo, `-b` strings, `-J` names and the `-T` name appended to
   a URL use it. The Windows-only ANSI paths of the command-line parser (`ConfigFileWireText`,
   `ConfigFileWireTextEncoding`, `ReadsArgumentsAsUtf8` and the typed-text-as-UTF-8 copy of the body that
   ADR-1360 kept for `xmpp`) are removed, since every build now reads as UTF-8.
3. A config file's bytes are read as UTF-8 with each byte UTF-8 cannot read kept as its surrogate escape, so
   a file written in a legacy code page still goes out as its own bytes (upstream test470), on every platform.
4. Every option value starting with a character in U+2000-U+203F is warned about on every platform.
5. `-V` on Windows lists `Unicode` between `threadsafe` and `UnixSockets`, as System32 curl prints it
   (`CurlVersionText.WindowsFeaturesLine`, `ManagedCurlVersion`).

## Consequences

- STD-286's repro sends `e6 97 a5 e6 9c ac` and creates `日本.txt` and `日本\語\f.txt` on Windows.
- Windows and Linux now share one text model, so the per-platform encoding tests collapse into one each.
- Out of this change and filed as their own task: the protocol libraries that still pick the ANSI code page
  on Windows for command-line text (dict, gopher, imap, mqtt, pop3, smtp and FTP credentials, ADR-0907), and
  `file://` escapes (ADR-0864). Until then those protocols send `?` for a character the code page lacks, as
  they did before this change.
- A `-J` name whose bytes are not valid UTF-8 keeps them as surrogate escapes on Windows as off it; System32
  curl falls back to the ANSI file API for such a name. Rare, and left as it is.

## Alternatives considered

- **Keep the mingw model (ADR-0838) and record the difference.** Rejected: the platform's curl is the
  Schannel build Windows ships, which is Unicode, and the ANSI model corrupts every non-ASCII URL, header,
  body and file name silently.
- **Keep the ANSI machinery behind a switch no production path sets.** Rejected: dead code that names a
  behaviour Curl no longer has.
