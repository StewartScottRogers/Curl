---
id: BL-7416
title: Give exit 56 again when a server resets at once after a TLS 1.3 handshake under -k on Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs]
requirement: none
created: 2026-12-26
completed:
---
# BL-7416 — Give exit 56 again when a server resets at once after a TLS 1.3 handshake under -k on Windows

## Goal

On Windows, a server that resets the connection at once after a TLS 1.3 handshake under `-k` ends Curl with exit 56 and `Recv failure: Connection was reset`, as curl 8.24.0 does.

## Context

A regression from commit 8b27a9990b (BL-7389), found by session lane 4 on 2026-12-26. Measured in 10 runs each on Windows, TLS 1.3, no client certificate asked, `-k`, reset 0 ms after the server's flight: curl 8.24.0 gives 56 `Recv failure: Connection was reset`; Curl before that commit 56 `Connection was aborted`; Curl after it 55 `Send failure: Connection was reset`. Curl now sends its request into the reset instead of meeting it in the read it had started ahead. With a CA file curl and Curl both give 55, and 1 s or later both give 56. BL-7389 has the commands. The gain of 8b27a9990b, a reset 8 s after the handshake, must stay.

## Acceptance criteria

- [ ] The case above gives curl's exit code and message in 20 runs of 20, or as often as curl itself does on the same computer.
- [ ] With a CA file, over TLS 1.2, and with resets at 1 s, 3 s and 8 s, nothing is further from curl than before; the counts are in the Notes.
- [ ] A focused, platform-neutral unit test pins it and fails without the fix.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: bdbb111f 050f5a77 748ececa c271975f 5b435bc9.
