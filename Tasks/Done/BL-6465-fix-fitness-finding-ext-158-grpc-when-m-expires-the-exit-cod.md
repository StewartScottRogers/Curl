---
id: BL-6465
title: Fix fitness finding EXT-158: grpc: when `-m` expires, the exit code is 22 "grpc-status 1 (CANCELLED)" or 28 at random
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs, Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/FitnessExt158Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6465 — Fix fitness finding EXT-158: grpc: when `-m` expires, the exit code is 22 "grpc-status 1 (CANCELLED)" or 28 at random

## Goal

EXT-158 from the outside fitness review of 2026-12-05T1410 no longer reproduces: grpc: when `-m` expires, the exit code is 22 "grpc-status 1 (CANCELLED)" or 28 at random. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `EXT-158`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (8 runs: 22 five times, 28 three times) · **Area:** extended protocol grpc
- **Server:** `ghcr.io/stefanprodan/podinfo:6.17.0` run as `./podinfo --grpc-port=9999`, published on `127.0.0.1:27900`.
- **Repro:** `for i in 1 2 3 4 5 6; do curl-port -s -m 1 -d '{"seconds":"3"}' grpc://127.0.0.1:27900/delay.DelayService/Delay -w "%{exitcode} "; done` → `22 22 28 28 22 22`. On 22, stderr is `curl: (22) grpc-status 1 (CANCELLED): HTTP/2 stream 3 was reset by the peer: Cancel.`
- **Cause:** the port sends `grpc-timeout` equal to `-m` (Grpc.md, Http2-Timeout-1), so the server cancels the stream at the same moment the local timer fires, and whichever arrives first sets the exit code.
- **Expected:** the user's own `-m` deadline always gives exit 28 "Operation timed out", as on every other scheme; an RST_STREAM CANCEL at or after the deadline the client sent maps to DEADLINE_EXCEEDED (grpcurl reports `Code: DeadlineExceeded`).
- **Actual:** as in Repro.
- **Likely location:** `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary/Client/GrpcProtocolHandler.cs`, the RST_STREAM-to-status mapping (Grpc-Transport.md, Http2-Errors-1), when the client's own deadline has passed.
- **Acceptance check:** the loop prints `28 28 28 28 28 28`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the loop prints `28 28 28 28 28 28`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/FitnessExt158Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the call sends `grpc-timeout` equal to `-m`, so the server cancels at the same moment the local watchdog fires; a RST_STREAM CANCEL (exit 22) or trailers CANCELLED/DEADLINE_EXCEEDED beat the watchdog's OperationCanceledException (exit 28). Fix: `GrpcProtocolHandler.CallOverStreamAsync` treats CANCELLED or DEADLINE_EXCEEDED (reset or trailers) as the user's own deadline when `-m` has elapsed on `context.TimeProvider` (from `OperationStarted` or the call start), and ends with exit 28 "Operation timed out after N milliseconds with M bytes received"; before `-m` has passed it stays 22. Tests: `FitnessExt158Tests` (SteppingClock, no sleeps). Grpc library 100% line and branch.

Measured against `ghcr.io/stefanprodan/podinfo:6.17.0` (`./podinfo --grpc-port=9999`, published on 127.0.0.1:27900) with the built `Hosts/Curl/Curl.Console` curl.exe: the finding's loop printed `28 28 28 28 28 28`; `-d {"seconds":"1"} -m 10` still exits 0, and `-m 1` on the 3 second delay exits 28 at 1.0055 s. The container was removed afterwards. The message counts bytes only from the call's own writes.

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 5a470a68 5d1556ac 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Blocked. fix and tests pushed; the podinfo loop (criterion 1) could not be run here, needs a real gRPC server to confirm 28 x6
- 2026-12-06: Blocked -> Doing. Criteria at claim: 5a470a68 5d1556ac 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. grpc: CANCELLED/DEADLINE_EXCEEDED after -m ends with exit 28; podinfo loop prints 28 x6
