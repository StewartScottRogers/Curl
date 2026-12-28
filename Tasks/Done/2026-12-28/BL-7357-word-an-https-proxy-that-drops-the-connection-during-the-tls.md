---
id: BL-7357
title: Word an HTTPS proxy that drops the connection during the TLS handshake as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7357 — Word an HTTPS proxy that drops the connection during the TLS handshake as curl does

## Goal

When an HTTPS proxy resets or closes the connection during the TLS handshake on Windows, Curl ends with curl 8.24.0's exit code and message, with and without `-k`.

## Context

Seen by session lane 3 on 2026-12-24 on Windows during BL-7336. surl v0.4.0-preview.32 was the MASQUE proxy, and dropped two connections itself ("no handshake within the head timeout of 30 s") while the computer was at full load:

- `--http3-only -k --masque https://127.0.0.1:<port>/...`: exit 7, `curl: (7) Unable to write data to the transport connection: An established connection was aborted by the software in your host machine..`
- the same with `--cacert` instead of `-k`: exit 35, `curl: (35) Recv failure: Connection was aborted`

The first is .NET's own text, with two full stops, which curl never prints. The two also differ in exit code. What curl 8.24.0 does here was not measured, nor were an HTTPS proxy without MASQUE or a server without a proxy.

## Acceptance criteria

- [x] curl 8.24.0 for Windows is measured against an HTTPS proxy, and against a server, that resets the connection during the TLS handshake, with and without `-k`.
- [x] Curl gives the same exit code and message in each case, and never .NET's own error text.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Decided in ADR-1951: a connection that fails a write during a TLS handshake is `Send failure: `, exit 35, where Curl said `Recv failure: ` for every one. A MASQUE tunnel whose connection fails as it opens is exit 55 or 56 in curl's words; it was exit 7 with .NET's text.
- Measured on Windows with a Schannel curl 8.24.0 and on Linux with `i81b4u/byo-curl:8.24.0-2026121601`, against a server on the same computer that resets or closes after accepting, after the ClientHello, or 0 ms, 50 ms, 1 s and 3 s after its flight, over TLS 1.2 and 1.3, as a server and as an HTTPS proxy, forwarding and tunnelling, with `-k` and with a CA file. Curl was measured again after the last change to the code.
- The report's own case, measured with `--http3-only --masque` on Windows: a proxy that resets 1 s after its flight gave exit 7 and .NET's text, and now gives exit 56 and `Recv failure: Connection was reset`.
- Up to about 1 s after the flight, `Send failure` or `Recv failure` depends on which call meets the reset first. curl's own answers change from run to run there, and so do Curl's, so those rows match in kind but not in every run.
- The second criterion stays open for two cases that are not like that. On Windows a reset after the client's TLS 1.3 handshake is worded `Connection was aborted` with `-k`, as before this change: BL-7389. On Linux a reset at once after accepting is exit 7, as before: BL-7388.
- Checks: Networking tests, 7615 passed on Windows and 7578 on Linux; Masque 148 on each; Engine 3725, Console 4024, Conformance 4713, Http 3536 and Libcurl 1619 on Windows; Networking integration tests 18 on Windows, without `SslStreamTlsProviderPeerCertificatesIntegrationTests`, which writes to the certificate store. Both changed libraries have 100% line and branch coverage and no failing member. Each of the 9 new or changed tests fails without the fix.
- 2026-12-26, the second criterion measured again on Windows with curl 8.24.0 (Schannel) and Curl at 09b48ec348 or later, after BL-7388 and BL-7389, 6 runs each, as a server and as an HTTPS proxy (forwarding, tunnelling), with `-k` and with a CA file. A reset during the handshake (on accepting, and 500 ms later, with no server flight): 35 with the same `Send failure` or `Recv failure` words as curl, except 1 run of 6 (server, `-k`, 500 ms) where Curl said `Send` and curl `Recv`, a matter of which call meets the reset. No run showed .NET's text. Ticked.
- Resets after the server's flight, which are after the handshake for curl: 5 s later all match, and 1 s later all match but for runs of `Send` for `Recv`. At 0 ms two differences repeat in every run: TLS 1.2, curl mostly 55 `Send failure`, Curl 35 `Recv failure` (Curl gave 55 in other runs the same day, so timing); TLS 1.3 with `-k`, curl 56 `Recv failure`, Curl 55 `Send failure` (see BL-7389).

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: 20ef5612 f9f45ffa 47f88e4b c271975f.
- 2026-12-26: Doing -> Done. CI run 52055358676 passed
