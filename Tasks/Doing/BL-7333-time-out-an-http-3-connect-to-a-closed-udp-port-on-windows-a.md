---
id: BL-7333
title: Time out an HTTP/3 connect to a closed UDP port on Windows as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7333 — Time out an HTTP/3 connect to a closed UDP port on Windows as curl does

## Goal

On Windows `--http3-only` to a UDP port nothing listens on ends with curl's exit code and message when a time limit is set.

## Context

Measured by session lane 4 on 2026-12-24, once each, on a busy computer, with the official Windows curl 8.24.0 and `--http3-only https://127.0.0.1:9/`. With `-m 30` both end with exit 56, `Failed to connect to 127.0.0.1:9 after <n> ms: Failure when receiving data from the peer`; curl after 8101 ms, Curl after 169 ms. With `-m 5` or `--connect-timeout 3` curl gives exit 28, `QUIC: recvfrom() unexpectedly returned -1 (errno=10054; Connection was reset)`, and Curl still exit 56. Why curl takes longer was not looked into.

## Acceptance criteria

- [ ] curl is measured again, several times, on a quiet computer, and the cause of its delay is named.
- [ ] Unit tests pin the exit code and message with and without a time limit.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: f5b69eb0 81880644 c271975f.
