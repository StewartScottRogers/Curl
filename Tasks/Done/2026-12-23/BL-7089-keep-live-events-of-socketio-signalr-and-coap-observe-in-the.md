---
id: BL-7089
title: Keep live events of socketio, signalr and CoAP observe in the -o file across --retry
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/SocketIo, Extended/Protocols/SignalR, Extended/Protocols/Coap]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7089 — Keep live events of socketio, signalr and CoAP observe in the -o file across --retry

## Goal

Events already received from a live stream stay in the `-o` file when `--retry` repeats the transfer.

## Context

Left over from BL-6989 (96060129f6, ADR-1692), which added `UnrepeatableOutput` for stomp, mqtt5, amqp, amqp1 and nats. These three also stream events that cannot be fetched again and do not declare it yet.

## Acceptance criteria

- [x] A test for each scheme shows the received events are kept and the repeat appends after them.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (session lane 6): `socketio` events, `signalr` hub calls and stream items (not a call's result) and CoAP observe notifications are now declared unrepeatable (ADR-1750). Each library's new test failed before the fix; it cuts the output back to the declared bytes between two runs, which is what the runner does (pinned by `CurlCommandRunnerRetryUnrepeatableOutputTests`); no `curl --retry` run was made end to end. Commit: `fix(extensions): BL-7089`.
## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: c4fa29e9 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51253904162 passed on Windows, Linux and quality; macOS tests are skipped
