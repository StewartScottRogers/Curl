---
id: BL-6120
title: Fix fitness finding EXT-132: --ws-repl never answers pings, never shows server messages and never answers the server's close while standard input stays open; the session ends with exit 2
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extension.WebSocketRepl.UnitLibrary/Session, Curl.Extension.WebSocketRepl.UnitTests/Session, Curl.Extension.WebSocketRepl.UnitTests/BlockingLineReader.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6120 — Fix fitness finding EXT-132: --ws-repl never answers pings, never shows server messages and never answers the server's close while standard input stays open; the session ends with exit 2

## Goal

EXT-132 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: --ws-repl never answers pings, never shows server messages and never answers the server's close while standard input stays open; the session ends with exit 2. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

This is an extension (Part B: extended protocols and extension options): it is judged against Curl's own documentation (`curl --extended-help`, `Documentation/Protocols.md`, `Documentation/Conformance/Extended/*.md`, the ADRs), never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (an important feature is broken: keepalive and interactive use) · **Confidence:** Confirmed (Windows: mock 2 runs, Autobahn 3 runs; Linux: Autobahn 1 run) · **Area:** `--ws-repl`, both platforms.
- **Mock server:** a one-shot WebSocket server on `127.0.0.1:28063` that sends the text `hi` and a ping `p1`, logs every client frame with its time, sends close 1000 after 3 s, then logs for 3 s more.
- **Repro:** `(python -I -c "import time;time.sleep(9)") | curl -sS -m 12 --ws-repl ws://127.0.0.1:28063/ -o rp4.out -w "[%{exitcode} t=%{time_total}]\n"`
  - Autobahn: `crossbario/autobahn-testsuite:25.10.1` fuzzing server on `127.0.0.1:28040`; `(sleep 6) | curl -sS -m 10 --ws-repl "ws://127.0.0.1:28040/runCase?case=3&agent=x"` (case 2.2, ping with payload), then fetch `ws://127.0.0.1:28040/updateReports?agent=x`.
- **Expected:** `--extended-help`: `--ws-repl` "shows each reply, and answers pings and closes". The plain `ws://` transfer against the same mock pongs at 0.00 s and shows `hi`, and Autobahn rates case 2.2 OK for it.
- **Actual (.NET):** the server logs no client frame — no pong, no close reply after its close at 3.07 s; `rp4.out` is never created; curl ends with `curl: (2) Unable to read data from the transport connection: An established connection was aborted by the software in your host machine..`, exit 2. Autobahn rates cases 2.1, 2.2, 2.6 and 2.10 FAILED (no pong within 1 s); Linux 2.2 is FAILED/UNCLEAN. With stdin at EOF (`< /dev/null`) the session works, but the client sends its close before the queued pong, and Autobahn 7.5.1 (a close with an invalid-UTF-8 reason) gets close code 1000 back instead of 1002/1007.
- **Likely location:** `Curl.Extension.WebSocketRepl.UnitLibrary/Session/WebSocketReplSession.cs`, `RunAsync`: it runs `SendLinesAsync(input, …)` before `ReceiveAsync` starts; `Console.In.ReadLineAsync` appears to block synchronously, so the receive loop does not run until stdin ends. Run the send and receive loops as separate tasks. The close-before-pong order and the 7.5.1 close code are in `AnswerPingAndViolationAsync` / `AnswerCloseAsync`.
- **Acceptance check:** with the repro, the server log shows a client pong (`opcode 10`, payload `p1`) at ~0.0 s and a client close right after the server's close at ~3.0 s; `rp4.out` contains `hi`; exit 0. Autobahn case 2.2 with stdin held open reports OK.

## Acceptance criteria

- [x] with the repro, the server log shows a client pong (`opcode 10`, payload `p1`) at ~0.0 s and a client close right after the server's close at ~3.0 s; `rp4.out` contains `hi`; exit 0. Autobahn case 2.2 with stdin held open reports OK.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Reproduced cause: `Console.In.ReadLineAsync` blocks its caller and ignores cancellation, and `RunAsync` called it
  before the receive loop started. Each line is now awaited on a thread-pool thread, abandoned when the session ends,
  and receiving starts first (ADR-1482).
- Also fixed, from the same finding: every ping is answered, not only a read's last one (Autobahn 2.10); a server
  close reason that is not UTF-8 gets close 1007 and exit 56 (7.5.1); nothing but a pong follows the client's close.
- Measured on Windows with a PowerShell loopback mock, stdin held open: pong `p1` at 0.08 s, server close at 3.02 s,
  client close 1000 at 3.08 s, `rp4.out` = `hi`, exit 0.
- Autobahn `crossbario/autobahn-testsuite:25.10.1` (image already on this machine), stdin held open: cases 2.1 to
  2.11 and 7.5.1 all `OK`, close `OK`.
- Linux and macOS: the change is platform-neutral (no path, OS error or certificate), and the new tests wait on
  scripted writes, not on scheduling.
- `touches` widened to the session folder and its tests (enum and outcome doc comments, new tests); no task in Doing
  names them.
- With stdin at EOF the client still sends close 1000 at once, so a server close arriving after that cannot be given
  its own code (ADR-1482, Consequences).
- Fast tests: the whole solution passed before the last ping change; after it the extension's 65 tests passed and
  `Curl.Console` built clean. `Measure-CodeQuality.ps1`: 100% line and branch, complexity at most 10, 0 failing.
- Filed BL-6123: the line read left pending by a server-ended session is lost to the next URL's session.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 1b3f7661 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. The ws-repl option now shows messages and answers every ping and the server's close while standard input stays open; Autobahn 2.1 to 2.11 and 7.5.1 OK (ADR-1482).
