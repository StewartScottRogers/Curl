---
id: BL-7546
title: Write curl's -v lines for an sftp proxy connect that fails and for tftp's failures
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.NegotiateProxyPersistence.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/SshProtocolHandler.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/SshFailedConnectTests.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/Internals.md, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpDownload.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpTimeLimits.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpTransferEvents.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpUpload.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitTests/TftpConnectionEndLineTests.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitTests/TftpHttpProxyTests.cs, Transfer/Engine/Curl.Engine.UnitTests/TftpUnresolvedSocksProxyTests.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7546 — Write curl's -v lines for an sftp proxy connect that fails and for tftp's failures

## Goal

The `-v` lines and error texts below equal curl 8.24.0's.

## Context

Found by session lane 6 on 2026-12-28 while measuring BL-7528 and BL-7534 with curl 8.24.0. Nothing listens on port 1.

- Windows and Linux, `-v -m 5 -x http://127.0.0.1:1 sftp://127.0.0.1:1/`: curl writes `* closing connection #0` before its error line; Curl does not.
- Linux, `-x socks4://127.0.0.1:1 tftp://127.0.0.1:1/x`, and the same with `socks4a`, `socks5`, `socks5h` and `--preproxy`: curl says `Send failure: Destination address required`, Curl `Send failure: Socket is not connected` (exit 97 in both). On Windows both say the latter. Curl's text is `TftpProtocolHandler.SocksProxyFailureMessage`. The Linux reference was `curlimages/curl`, a musl build.
- Linux, `-v -m 1 tftp://127.0.0.1:1/x`: curl ends with `* closing connection #0`, Curl with `* shutting down connection #0`.
- Both, the same command: curl writes `set timeouts for state 0; Total 1000`, Curl the milliseconds left, such as `Total 869`.

Where the `sftp` line is lost was not looked into; `touches` names only the `tftp` side.

## Acceptance criteria

- [x] Each case in Context is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Done in 1216b343b4, session lane 6, 2026-12-28.
- `sftp` and `scp`: `SshProtocolHandler` wrote no closing line for any failed connect, with or without a proxy. It does now. Under `-f` a proxy that refuses the CONNECT is exit 22, as for the other protocols.
- `tftp` through a SOCKS proxy: `Destination address required` off Windows. Measured on Linux with a glibc and a musl build; not measured on macOS.
- `tftp` and `-m`: the end depends on what ended the transfer, not on the platform. `-m` notes its message and ends with `closing connection`; the retries running out and `-Y` end with `shutting down connection`. On Windows port 1 answers with an ICMP error, which is why it looked like a platform difference.
- Also fixed: `tftp` through an HTTP proxy that never answers waited for ever; it now ends at `--connect-timeout`, 300 seconds by default, with exit 28 `Proxy CONNECT aborted due to timeout`. `-m` there, and `-Y` on a direct transfer, had no last lines.
- `Total` stays the milliseconds left, as in curl, which printed 1988 and 1879 for `-m 2` once the server had answered. Curl's first number is lower because its own start counts: 584 to 920 for the first `-m 1` transfer of a run, 999 for the second. Measured with the JIT build; a native build was not measured.
- Measured 2026-12-28, 82 command lines, against curl 8.24.0 on Windows (Schannel) and Linux (`curlimages/curl`, and 8.24.0-rc2 on glibc). No case of Context differs but for `Total`. What still differs:
  - The second `tftp` transfer lacks the DNS cache line, on both platforms: filed as BL-7547.
  - One `scp` run through a silent proxy with `-m` lost its last two lines, on Linux: filed as BL-7548.
  - A download's bytes, and the `-w` text of several URLs, come earlier in the merged output than curl's, which holds standard output back.
  - The SSH backend line names WinCNG in the Windows reference and OpenSSL in Curl.
  - 8.24.0-rc2 words a proxy's `--connect-timeout` differently from 8.24.0; Curl has 8.24.0's words.
- The missing final newline of `HttpProtocolHandlerTests.NegotiateProxyPersistence.cs` is added in the same commit.
- The GitHub check passed on Windows and Linux with every gate (run 52325822003), before one last rebase that brought only a WireGuard test and task files.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 53d2beac 93ec4497 c271975f.
- 2026-12-28: Doing -> Done. CI run 52337934725 passed
