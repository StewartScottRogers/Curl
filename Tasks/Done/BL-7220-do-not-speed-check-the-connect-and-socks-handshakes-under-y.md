---
id: BL-7220
title: Do not speed-check the CONNECT and SOCKS handshakes under -Y
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/TransferPerformer.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Parsed.cs, Transfer/Engine/Curl.Engine.UnitTests, Transfer/Core/Curl.Core.UnitLibrary/LowSpeedWatchdog.cs, Transfer/Core/Curl.Core.UnitTests/LowSpeedWatchdogTests.cs, Hosts/Libcurl/Libcurl.UnitTests/Options/LowSpeedOptionTests.cs, Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerSpeedLimitTests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-26
---
# BL-7220 — Do not speed-check the CONNECT and SOCKS handshakes under -Y

## Goal

-Y/-y does not end a transfer while it is still waiting for a proxy to open the tunnel, as curl does not.

## Context

Found by BL-7055. Measured 2026-12-23 on Windows, curl 8.24.0, `-Y 100 -y 2` against a silent proxy that closes after 9 s: `-x socks5h://... http://h.invalid/t` exit 97 `Failed to receive SOCKS response, proxy closed connection`, and `-x http://... mqtt://h.invalid/t` exit 56 `Proxy CONNECT aborted`. Curl ends the SOCKS case with exit 28 after about 3 s. A forward proxy (`http://` through `-x http://`) is speed-checked by both, exit 28.

## Acceptance criteria

- [x] The SOCKS case and a CONNECT case end as curl's do, pinned by unit tests.
- [x] Changed libraries stay inside the four quality gates and their fast tests pass.

## Notes

Cause: the -Y watchdog started with the attempt, so the SOCKS, CONNECT and TLS handshakes were speed-checked. Fix (ADR-1947): for a scheme whose handler reports the transfer started, the watchdog is paused when the context is made and resumes at that report, with its one-second checks counted from there. A scheme not listed is checked from the start, as before.

Measured 2026-12-25 on Windows, `-Y 100 -y 2`, loopback proxies and servers that close after 9 s, curl 8.24.0 against the built Curl: the same exit code and stderr line in all 15 cases (SOCKS5 and SOCKS4a silent: 97 at 9 s; CONNECT silent: 56 at 9 s; tunnel or SOCKS opened at 5 s then silent: 28 at 7 s; silent TLS: 35 at 9 s; silent FTP: 56 at 9 s; silent HTTP and DICT server: 28 at 2 s). On Linux only curl was measured (it also ran past a silent SOCKS or CONNECT proxy); the built Curl was not compared there.

Tests: Engine, Core, Libcurl, Api, Console and both Conformance test projects pass on Windows; Engine also on Linux. With the new call removed, 3 of the 4 cases then in LowSpeedBeforeTransferStartTests failed. Fake handlers in existing tests now report the transfer started, as the real handlers do.

Gates: Measure-CodeQuality Core 0 failing members; Engine had one branch (no URL) uncovered, closed by a further test and confirmed with coverage (100% line and branch on that method). Format clean.

Not checked: macOS; proxies that close cleanly rather than reset; a later -L hop is still checked while it connects; the socket-action API's low-speed deadline (TransferSocketWait) is unchanged; a scheme-less URL with --proto-default tftp would never be checked (read in the code).

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 9d7e35cb 9d90c317.
- 2026-12-26: Doing -> Done. CI run 51918803256 passed
