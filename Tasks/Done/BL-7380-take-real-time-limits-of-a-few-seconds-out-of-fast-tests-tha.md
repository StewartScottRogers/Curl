---
id: BL-7380
title: Take real time limits of a few seconds out of fast tests that expect something other than a timeout
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Mcp/Curl.Mcp.UnitTests, Hosts/Curl/Curl.Console.UnitTests, Transfer/Engine/Curl.Engine.UnitTests, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-25
---
# BL-7380 — Take real time limits of a few seconds out of fast tests that expect something other than a timeout

## Goal

No fast test can fail because a real time limit of a few seconds or less, one it is not about, passed on a busy computer.

## Context

Tests that give Curl `-m`, `--connect-timeout` or a server timeout on the system clock, while expecting something other than that timeout, fail on the Windows CI computer (see BL-7379).

## Acceptance criteria

- [x] Every such test found runs on a test clock, has no limit, or has one no busy computer can reach; none is skipped, and no limit a test pins is loosened.

## Notes
- **Closing, 2026-12-25.** The criterion was written after the task was claimed. The coordinator checked it against the request made to session lane 2 and claimed the task again with it unchanged. CI run 51748380252 on `58a95bb974`, which holds the change, passed.

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: fbecace0.

Session lane 2, 2026-12-25. Searched tracked `*UnitTests` sources for the time options and for `TimeSpan` limits, the Ftp tests and upstream case 1792 left to lane 7.

| Test | Limit on the system clock | Result |
|---|---|---|
| McpCurlToolWebSocketReplTests (2 tests) | `-m 5` | removed (BL-7379) |
| McpCurlToolHookStandardErrorTests, `--oauth2-device` | `-m 20` | removed |
| CurlCommandRunnerFatalErrorTests, fatal setup under `-Z` with `-m` | `-m 5` | `-m 3600`: the test is about `-m` being set, not its length |
| EngineCompositionDnsTraceTests (every `ConnectAsync` case) | `--connect-timeout 1`, `-m 5`, `-m 1` | clock that does not move (`TimerManualTimeProvider`); the values pinned in the trace lines are unchanged |
| Http3StreamConnectionTests.Http3Context | 1 s connect timeout | removed |
| HttpProtocolHandlerTests.Http3LogContext | 1000 ms connect timeout | removed |
| Smtp and Pop3 FitnessStd579To587Tests, QUIT reply outlasts the server response timeout | 50 ms server response timeout | `ExpiresAfterQuitClock`: the 50 ms stays, and can pass only for a reply waited for after QUIT |

Looked at and left:
- Tests that expect the timeout they give (for example the 50 ms connect-timeout cases of Imap, Pop3 and Smtp).
- CurlCommandRunnerTests `--connect-timeout 10 -m 20` (the handler answers at once; the values are what it pins), ReusedStartTlsCertificateCheckTests `-m 60`, WireGuardHttp3EndToEndTests `--connect-timeout 600`.
- Conformance.Extended cases with `-m` already run on test clocks (UnmovingClockRun, TimerJumpingRun and the per-surface manual clocks).
- The upstream cases run by Curl.Conformance.UnitTests use upstream's own limits on the system clock by design; not changed here.
- Cgr034Tests.SocketAction_TimeoutAgainstASilentServer is BL-7348.

Checks: Curl.Mcp.UnitTests 717, Curl.Console.UnitTests 4024 (43 skipped), Curl.Engine.UnitTests 3725 (7 skipped), Http 3516 (44 skipped), Pop3 504 (8 skipped), Smtp 562 (9 skipped), all passed. No product code changed.
- 2026-12-25: Doing -> Backlog. claimed before its criteria were written; claiming it again with them
- 2026-12-25: Backlog -> Doing. Criteria at claim: ea603503.
- 2026-12-25: Doing -> Done. CI run 51748380252 passed
