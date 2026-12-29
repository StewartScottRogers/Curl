---
id: BL-7607
title: Name a refused TLS handshake on Windows as curl does when the close comes late or through a proxy
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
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

- [ ] The servers of ADR-1558 and BL-5388 are measured again with curl 8.24.0's Schannel build, with delays of 0, 2, 5, 20, 50, 200 and 3000 ms, at least 20 runs each.
- [ ] Curl gives the answer that curl gives in most runs for points 1 to 5; a case that cannot match is named in ADR-1558 with its reason.
- [ ] The BL-7389 and BL-7601 cases still match.
- [ ] Unit tests pin each rule on Windows.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 27af20a2 b6429b12 540d15f0 b709743e c271975f efc6e1b7.
