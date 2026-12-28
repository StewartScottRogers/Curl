---
id: BL-7468
title: Fix fitness findings STD-626, STD-627: active FTPS crashes, and FTP data connections ignore --resolve
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7468 — Fix fitness findings STD-626, STD-627: active FTPS crashes, and FTP data connections ignore --resolve

## Goal

STD-626, STD-627 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-626 [High] (new): Active-mode FTPS (`-P` with `--ssl`, `--ssl-reqd` or `ftps://`) always crashes with "Object reference not set to an instance of an object"

- Confidence: Confirmed
- Protocol/area: ftp/ftps, active mode with a protected data channel
- Repro: any FTP server that accepts `AUTH SSL`/`AUTH TLS`, `PBSZ 0`, `PROT P` and `EPRT`/`PORT` (tested with a short Python `ssl` mock: on RETR/LIST/STOR it connects back to the EPRT address and does a server-side TLS handshake). `curl -sS -m 5 -k --ssl-reqd -P - ftp://127.0.0.1:P/f`; also `.../` (listing), `-T file`, `-P 127.0.0.1 --disable-eprt`, `--ssl`, `--ftp-ssl-control`.
- Expected: curl 8.24.0 (Windows) and 8.18 (Linux) transfer the file, exit 0.
- Actual: `curl: (2) Object reference not set to an instance of an object.`, exit 2, nothing downloaded, upload never stored. The server sees the data-channel TLS handshake end with EOF. Every run, Windows and Linux. Plain active FTP and passive FTPS work.
- Likely location: `Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, `StartDataHandshake` dereferences `dataConnectLimit!.Token`, which is only set when the client dials (passive mode).
- Acceptance check: the repro prints the file and exits 0; upload and listing likewise.

### STD-627 [High] (new): FTP data connections ignore `--resolve` and `--connect-to`: the host name is looked up again and data goes to (or fails at) a different address

- Confidence: Confirmed
- Protocol/area: ftp/ftps passive mode, `--resolve`, `--connect-to`
- Repro: FTP server on 127.0.0.1:P, then `curl -sS -m 5 --resolve x.invalid:P:127.0.0.1 ftp://x.invalid:P/f`; also `--resolve '*:P:127.0.0.1'`, `--connect-to x.invalid:P:127.0.0.1:P`, `--disable-epsv`. To see the wrong target on Linux: put `127.0.0.3 r.test` in /etc/hosts and run `curl -sv --resolve r.test:P:127.0.0.1 ftp://r.test:P/f`.
- Expected: curl 8.24.0 (and 8.18) opens the data connection to the same address as the control connection; file downloaded, exit 0.
- Actual: `curl: (6) Could not resolve host: x.invalid`, exit 6. With a name DNS does know, `-v` shows `Connecting to 127.0.0.1 port N`, then `IPv4: 127.0.0.3`, `Trying 127.0.0.3:N...`: the data connection goes to the DNS address, not the override. So a test against a staging override sends the data connection (and with `-T`, the upload) to the public host of that name, if it listens. Also applies to any name with several addresses. Only a port-independent `--connect-to ::127.0.0.1:P` works.
- Likely location: `FtpSession.cs`, `ConnectToPassiveAddressAsync` / EPSV dial: passes the URL host name and data port to the connector; curl reuses the control connection's peer address.
- Acceptance check: all repros exit 0; `-v` shows `Trying 127.0.0.1:N` for the data connection.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-626's acceptance check holds on the platforms it names.
- [x] STD-627's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Both findings reproduced on this branch before the fix and no longer do, on Windows and Linux, against a loopback FTP and FTPS server in C#.

**STD-626.** `-P` crashed only when the server connected back after its `150`: the connection was then accepted by the wait after the reply, which started no TLS handshake. `AcceptDataConnectionAsync` starts it now, once the accept lines are written. curl 8.24.0 was measured for a download, a listing, an upload, `--disable-eprt`, a refused `EPRT`, `--ftp-ssl-control`, `--ssl`, `ftps://`, two URLs, a server that sends no TLS (exit 35), and a stalled handshake:

- `Established 2nd connection` comes after the handshake's lines, and before the `150` when the handshake ends first.
- A stalled handshake ended by `-m` or `--connect-timeout` is exit 28, `Operation timed out after N milliseconds with 0 out of 6 bytes received` (no size for a listing or an upload), then `closing connection #0`. A passive one stays `connect timeout`.
- A failed data handshake, active or passive, is followed by `shutting down connection #0`.
- `Data conn was not available immediately` is also written when the server connected first but the handshake still runs as the `150` arrives.

**STD-627.** curl dials the data connection on the control connection's peer address and looks no name up. `--resolve` is not consulted again. A `--connect-to` entry is matched with the control connection's host and port; its host is then dialled, for `EPSV`, `PASV` and `--no-ftp-skip-pasv-ip` alike, on the port the server named (`ConnectTarget.ConnectToMatch`). When that host is itself a name given by `--resolve` for the control port only, curl looks it up again and fails with exit 6, and so does Curl. Through a proxy the proxy is asked for the URL's host, or the `--connect-to` host. In `-v`, the second connection is named by the host the control connection connected to (also in active mode and on a reused connection), and a SOCKS tunnel's line is `Opened 2nd SOCKS connection`.

58 passive and connect-to rows and 28 active rows were compared with curl 8.24.0 on both platforms. What still differs is the TLS library's own lines, the reference build's user agent and c-ares text, and where a line falls when the server's connect and its `150` arrive together. Two `-v` differences that are older than this task are filed separately: curl writes no `> USER` line after `AUTH`, and writes `Hostname 127.0.0.1 was found in DNS cache` before `EPRT` on a reused connection.
## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 5817ca02 be9e4e6e 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52211066811 passed
