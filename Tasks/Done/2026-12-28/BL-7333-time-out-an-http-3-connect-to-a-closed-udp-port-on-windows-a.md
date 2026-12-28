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
completed: 2026-12-27
---
# BL-7333 — Time out an HTTP/3 connect to a closed UDP port on Windows as curl does

## Goal

On Windows `--http3-only` to a UDP port nothing listens on ends with curl's exit code and message when a time limit is set.

## Context

Measured by session lane 4 on 2026-12-24, once each, on a busy computer, with the official Windows curl 8.24.0 and `--http3-only https://127.0.0.1:9/`. With `-m 30` both end with exit 56, `Failed to connect to 127.0.0.1:9 after <n> ms: Failure when receiving data from the peer`; curl after 8101 ms, Curl after 169 ms. With `-m 5` or `--connect-timeout 3` curl gives exit 28, `QUIC: recvfrom() unexpectedly returned -1 (errno=10054; Connection was reset)`, and Curl still exit 56. Why curl takes longer was not looked into.

## Acceptance criteria

- [x] curl is measured again, several times, on a quiet computer, and the cause of its delay is named.
- [x] Unit tests pin the exit code and message with and without a time limit.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured again on 2026-12-27, the official curl 8.24.0 and a native build of Curl, `--http3-only https://127.0.0.1:9/`, five runs each. With `-k`, and with `--cacert`, under `-m 1`, `-m 5`, `--connect-timeout 3` and `-m 30`, both are exit 56, `Failed to connect to 127.0.0.1:9 after <n> ms: Failure when receiving data from the peer`, in every run. So the product needed no change; the test added pins the message under each kind of time limit, beside the test without one.
- Cause of curl's delay: it loads the Windows system certificate stores (its default native CA) before it reads the socket, about 8.5 s on this computer (`-v --trace-time`: the gap before `Native: Windows System Stores ROOT+CA`). Without `-k` or `--cacert`, `-m 30` still ends with exit 56 after 8.5-9 s, and `-m 1`, `-m 5` and `--connect-timeout 3` are spent by the time the load ends, so curl reports exit 28 with the `recvfrom()` text after 9-10 s. Curl loads the stores without that wait and answers 56 at once. That is curl's speed, not its behaviour, and is not copied.

## Log

- 2026-12-24: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: f5b69eb0 81880644 c271975f.
- 2026-12-27: Doing -> Done. CI run 52102725360 passed
