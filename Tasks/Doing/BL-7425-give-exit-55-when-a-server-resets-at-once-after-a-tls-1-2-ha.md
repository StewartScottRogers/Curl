---
id: BL-7425
title: Give exit 55 when a server resets at once after a TLS 1.2 handshake on Windows, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7425 — Give exit 55 when a server resets at once after a TLS 1.2 handshake on Windows, as curl does

## Goal

On Windows, a server that resets the connection at once after a TLS 1.2 handshake ends Curl with exit 55 and `Send failure: Connection was reset`, as curl 8.24.0 (Schannel) does.

## Context

Measured by session lane 4 on 2026-12-26 beside BL-7416: TLS 1.2, reset 0 ms after the server's flight, curl 8.24.0 exits 55 and Curl 35, 20 runs of 20, the same before and after BL-7416 (ADR-1979). An earlier count in BL-7389, with `--cacert`, had Curl at 35 in 13 of 20 runs and 55 in 7, so timing plays a part. Exit 35 says that the handshake failed; for curl it had succeeded.

## Acceptance criteria

- [ ] The case above, with `-k` and with a CA file, gives curl's exit code and message as often as curl itself does on the same computer; the counts are in the Notes.
- [ ] A reset during the handshake still gives exit 35, and TLS 1.3 and the later resets of BL-7416 are unchanged.
- [ ] A focused, platform-neutral unit test pins it and fails without the fix.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 259a79b2 9c6f4988 748ececa c271975f.
