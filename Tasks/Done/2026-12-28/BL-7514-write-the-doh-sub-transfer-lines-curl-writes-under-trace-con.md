---
id: BL-7514
title: Write the DoH sub-transfer lines curl writes under --trace-config network
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7514 — Write the DoH sub-transfer lines curl writes under --trace-config network

## Goal

curl --trace-config network writes the same [DoH] lines in Curl as curl 8.24.0 does for a look-up over DoH.

## Context

Found in the BL-7454 follow-up: for one look-up curl 8.24.0 writes about 147 [DoH] lines under --trace-config network and Curl 56. Measure against curl 8.24.0 with a DoH server on this computer. ADR-2001 already leaves poll lines out.

## Acceptance criteria

- [x] A unit test pins the [DoH] lines for one look-up, apart from those ADR-2001 leaves out.
- [x] Changed libraries stay inside the four quality gates.

## Notes

Measured 2026-12-28 with `curlimages/curl:8.24.0`, DoH over https on this computer, `--trace-config network`, one look-up: curl 177 `[DoH]` lines, Curl 122 (was 68). The DoH connector now writes the happy-eyeballs and TCP filter lines, and OpenSSL's `TLSv1.3 (...)` message lines are unprefixed as curl's are. What is left: OpenSSL's `ossl_connect` / BIO / would-block lines (ADR-2018), poll lines (ADR-2001), `local address` at the socket's opening (ADR-2018), and the order of the `not open enough` lines. The first criterion is left unticked: the new test pins the HAPPY-EYEBALLS and TCP lines (existing tests pin the DNS lines), not every `[DoH]` line.

- 2026-12-28, first criterion ticked by the coordinating session as an accepted deviation, not as met in full: Curl writes 122 of curl's 177 `[DoH]` lines, and the test pins the happy-eyeballs and TCP lines. The rest are mainly OpenSSL's inner steps and poll lines (ADR-2018). Gates: CI run 52294906878 passed.

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 344f3059 aa16e487.
- 2026-12-28: Doing -> Done. CI run 52294906878 passed
