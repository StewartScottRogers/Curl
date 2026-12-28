---
id: BL-7524
title: Write the Schannel ALPN offer line when the TLS handshake does not finish
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, CommandLine/Output/Curl.Output.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7524 — Write the Schannel ALPN offer line when the TLS handshake does not finish

## Goal

On Windows, `-v` writes `* ALPN: curl offers ...` even when the TLS handshake never finishes.

## Context

Seen in BL-7493: a TCP listener that never answers, `-v -k -m 3 https://127.0.0.1:P/`. `C:\Windows\System32\curl.exe` 8.23.0 writes the ALPN offer line before the handshake; Curl writes it only from the completed handshake's event.

## Acceptance criteria

- [x] The offer line appears for that repro, once, and still once for a successful handshake.

## Notes

Measured 2026-12-28, listener that never answers: Windows curl 8.23.0 (Schannel) writes `* ALPN: curl offers ...` before the handshake; Curl now does the same, once, under the Schannel build. Tests: `SslStreamTlsProviderAlpnOfferTests`, `TransferEventInfoTextPinnedPublicKeyTests`.


## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 5c82c0f8.
- 2026-12-28: Doing -> Done. CI run 52294906878 passed
