---
id: BL-7633
title: Word a NUL byte in a header as curl does on each platform
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7633 — Word a NUL byte in a header as curl does on each platform

## Goal

The exit 8 message for a NUL byte in a header is the one curl 8.24.0 prints on each platform.

## Context

Measured while doing BL-7626 with a CONNECT reply `HTTP/1.1 200 OK\r\n a\0b\r\n\r\n`: the official curl 8.24.0 Windows build (mingw, LibreSSL) prints `Nul byte in header`, a curl 8.24.0 OpenSSL build on Linux prints `NUL byte in header`; Curl prints `NUL byte in header` everywhere (`HttpProxyTunnel.NulByteInHeader`, `HttpTransferMessages.NulByteInHeader`). Only the CONNECT case was measured here; read the upstream source to learn whether the two texts differ by version or by build before changing either, and check what the Schannel build prints.

## Acceptance criteria

- [x] A response head and a CONNECT reply with a NUL byte give the same stderr and `-v` line as curl on Windows and on Linux, each pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Does not reproduce (lane 7, 2026-12-29): curl 8.24.0 prints `NUL byte in header` on both platforms, as Curl already does. No code changed, so no library's gates moved; no ADR; `ConnectReplyHeadOutput.cs` untouched.

Measured, exit 8 with `* NUL byte in header` and `curl: (8) NUL byte in header`:
- official curl 8.24.0 Windows (mingw, LibreSSL): NUL in a header, in the status line, folded onto the status line; each direct and through `-p` CONNECT. A NUL in a chunked trailer, direct only.
- Windows Schannel `System32\curl.exe` 8.23.0: the same cases, the same text.
- curl 8.24.0 OpenSSL build on Linux (WSL): status line through CONNECT, folded line direct and through CONNECT, head line (first lines of that output were cut off).
- the CONNECT `-v` line for the folded case is `< HTTP/1.1 200 OK a<NUL>b` on Windows.

The mixed-case `Nul byte in header` is older curl: Ubuntu's 8.18.0 printed it on Linux here (direct cases), as the gap report CGR-116 records for 8.22.0 and 8.18.0. So it differs by version, not by platform or build. Upstream 8.24.0 `lib/http.c` (copied under `Curl.Conformance.UnitTests/CurlTestCases`) says `NUL`. The Context's Windows reading was most likely taken from an older curl; which binary was not established.

Already pinned by platform-neutral tests, run here: `Cgr116Tests`, `Cgr236Tests`, `Std453RefusedHeadInfoLineTests` (1350 passed, 12 skipped with the handler tests in the filter), and `HttpProxyTunnelTests` with `TcpConnectorTests.RefusedConnectFirstLine` (147 passed).

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: cc7809a4 c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed; does not reproduce, no code change
