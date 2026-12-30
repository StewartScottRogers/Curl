---
id: BL-7607
title: Name a refused TLS handshake on Windows as curl does when the close comes late or through a proxy
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests, Documentation/Planning/Decisions/ADR-1558-a-verified-schannel-read-that-decrypted-a-refusal-alert-is-the-aborted-receive-when-a-reset-follows.md, Documentation/Planning/Decisions/ADR-1991-a-malformed-handshake-message-once-connected-is-exit-35-on-the-schannel-build.md]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7607 — Name a refused TLS handshake on Windows as curl does when the close comes late or through a proxy

## Goal

When a server refuses a TLS handshake with an alert, Curl on Windows gives curl 8.24.0's exit code and text for every delay between the alert and the close, directly and through an HTTPS proxy.

## Context

Left over from BL-7601; the measurements are in its Notes and in ADR-1558. All on loopback.

1. `--cacert`, close 50 or 200 ms after the alert: Curl says `Recv failure: Connection was aborted`, curl names the status. The cause is the 250 ms `AlertResetWait`; with 20 ms Curl matched 20 of 20 at 200 ms and 16 of 20 at 50 ms.
2. Through an HTTPS proxy, reset 3 s later: Curl nearly always says aborted, curl names the status in 24 of 24 runs, so BL-5388's rule is too broad.
3. `--cacert`, TLS 1.3, Kestrel: Curl names the status in 20 of 20 runs, curl says aborted in 20 of 20.
4. TLS 1.2, reset at once: Curl exits 56, curl 55.
5. `-k`, TLS 1.2, close or reset 5 to 20 ms after the alert: Curl says aborted, curl says `SEC_E_DECRYPT_FAILURE`. For the close, Curl was right before BL-7601, which accepted this for the usual case.

## Acceptance criteria

- [x] The servers of ADR-1558 and BL-5388 are measured again with curl 8.24.0's Schannel build, with delays of 0, 2, 5, 20, 50, 200 and 3000 ms, at least 20 runs each.
- [x] Curl gives the answer that curl gives in most runs for points 1 to 5; a case that cannot match is named in ADR-1558 with its reason.
- [x] The BL-7389 and BL-7601 cases still match.
- [x] Unit tests pin each rule on Windows.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Commit: `fix(networking): BL-7607 ...`.

**Cause.** Curl waited up to 250 ms for a reset after the alert, where curl reads about 15 ms after the handshake. Inside an HTTPS proxy's
tunnel every alert was worded as an aborted receive. And after a send that met the reset, Curl still read the alert, exit 56, where curl stops with exit 55.

**Fix.** `AlertResetWait` is 10 ms; the tunnel rule of BL-5388 is gone; with the server verified, a failed send stands (exit 55).

**Measured** (native build and curl 8.24.0 Schannel, 20 runs a case, TLS 1.2 and 1.3, `-k` and `--cacert`, close and reset after 0, 2, 5, 20,
50, 200 and 3000 ms). Curl's most frequent answer is curl's in 48 of 60 direct cases and 100 of 112 through an HTTPS proxy that ends
with or without a reset. A third proxy, which closes without `close_notify`, was measured with 10 runs only.
`openssl s_server -Verify 1 -verify_return_error`: the same in 80 of 80 runs. BL-7389's and BL-7601's cases still match, 20 of 20 each.

- Point 1 matches. Point 2 matches for late ends, and for early ones over TLS 1.2 and under `-k`.
- Point 4 matches with `--cacert` for resets up to 5 ms; at 20 ms, and under `-k`, it does not.
- Points 3 and 5 do not match. ADR-1558 has a table of every case that differs, with its reason.

**Other callers of what changed.** `SslStreamConnection` and `TlsFailureMessages` serve every protocol over TLS, libcurl, `Curl.Api`, the MCP server and
the extensions that make a TLS provider (Dane, EncryptedDns, ObliviousDoh); `AlertResetWait` also serves the hand-built client. The new exit 55 rule
shows only where a caller reads after a failed write: `HttpConnectionSend` and the CONNECT request (`HttpProxyTunnelRequestSender`).
Tested with both builds, 20 runs a case, TLS 1.2, closing or resetting servers: `wss`, `https` with HTTP/2 offered, `imaps`, and an HTTPS proxy that itself refuses.
`wss`, `imaps` and HTTP/2 now match for late ends, where most were wrong before. libcurl and the extensions were not run.
The refusing proxy could only be measured with `--proxy-insecure`: verified, both builds end with exit 60 because the test certificate has no revocation list.

**Left, only text or 55 for 56.** With `--cert` from a file over TLS 1.2 the hand-built client names the alert's own status where curl says `SEC_E_DECRYPT_FAILURE`, and has
no exit 55 rule. `imaps` with a reset at once says aborted where curl says reset. A malformed handshake message inside a proxy's tunnel now names
its status, exit 56; that was not measured, before or now.

**Checks.** Build 0 warnings; 72,803 fast tests; 25 Networking Integration tests. No changed member is outside a gate; the ten members of
Curl.Networking that the measurement lists are unchanged ones that other projects' tests cover.

**GitHub check.** The whole CI run passed (run 52663139811) for these commits rebased onto BL-7623. They were then rebased onto BL-7622, which changes no Networking file; Curl.Networking was rebuilt and retested here before the push. The two leftovers are filed as BL-7630 (`--cert`) and BL-7631 (`imaps`).

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 27af20a2 b6429b12 540d15f0 b709743e c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52667463751 passed
