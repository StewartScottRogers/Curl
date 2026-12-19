---
id: BL-6909
title: Fix fitness findings: Linux @directory arguments and DoH connect-timeout text differ from curl 8.24.0 (STD-493, 498)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/ConfigFileApplier.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/HeaderFileText.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/DiskDataFileReader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/DohDnsResolver.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6909 - Fix fitness findings: Linux @directory arguments and DoH connect-timeout text differ from curl 8.24.0 (STD-493, 498)

## Goal

Findings STD-493, STD-498 from the outside fitness review of 2026-12-18T1524 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`, LibreSSL, no Schannel build); Schannel-only text is checked against System32 `curl.exe` 8.23.0. Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that each finding still reproduces on the current branch first.

The findings, verbatim:

### STD-493: Linux `@<directory>` arguments: `-K dir` and `-H @dir` exit 26, and several options add an extra "Failed to open" line

- **Severity:** Low · **Confidence:** Confirmed · **Area:** command line, reading files · **Platform:** Linux
- **Repro:** `mkdir dir`, then each of: `curl -sS -K dir http://127.0.0.1:P/echo`; `curl -sS -H @dir http://127.0.0.1:P/echo`; `-d @dir`; `--data-urlencode a@dir`; `--variable v@dir`; `-w @dir` (each with the same URL).
- **Expected (byo-curl 8.24.0):** `-K dir` and `-H @dir` send the request, exit 0. `-d`, `--data-urlencode`, `--variable` and `-w` exit 26 with only `curl: option X: error encountered when reading a file` and the `--help` line.
- **Actual:** `-K dir`: `curl: cannot read config from 'dir'`, exit 26. `-H @dir`: `curl: Failed to open dir`, exit 26. The others add a first line `curl: Failed to open dir` (`--variable`: `curl: Failed to open dir: Permission denied`). Windows matches curl.
- **Likely location:** the command line's file-argument readers (config, header and data readers in `CommandLine/Cli`).
- **Acceptance check:** on Linux each repro's stderr and exit code equal curl 8.24.0's above.

### STD-498: a DoH server that accepts but never answers: "Resolving timed out" instead of curl 8.24.0's "Connection timeout"

- **Severity:** Low · **Confidence:** Confirmed (official 8.24.0 Windows; curlimages and byo-curl 8.24.0) · **Area:** DoH · **Platform:** Windows, Linux
- **Server:** an HTTPS server that completes TLS and never answers a POST (`openssl s_server -www`).
- **Repro:** `curl -sS --connect-timeout 3 --doh-insecure --doh-url https://localhost:P/dns-query http://target.test:Q/a`; also with no timeout option (300 s default).
- **Expected (curl 8.24.0):** `curl: (28) Connection timeout after 3001 ms` (`… after 300001 ms` with the default). With `-m 5` both say `Resolving timed out after 5001 milliseconds`, which the port matches.
- **Actual:** `curl: (28) Resolving timed out after 3012 milliseconds`. Exit 28 matches.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/DohDnsResolver.cs`: the text when the connect timeout (not `-m`) ends a DoH sub-transfer.
- **Acceptance check:** with `--connect-timeout` the repro prints `Connection timeout after N ms`; with `-m` it still prints `Resolving timed out after N milliseconds`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test files and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-493's acceptance check holds on the platforms it names.
- [x] STD-498's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey: no new universal primitive is needed; these are curl's own output and error texts, hand-built in the existing libraries. Platform-bound code stays behind its existing interface.

Measured 2026-12-19 with curlimages/curl 8.24.0 on Linux (DoH server: `openssl s_server -www` in a container). Still reproducing: `-K dir`, `-H @dir`, `--proxy-header @dir` and `config = "dir"` read the directory as empty (exit goes on to the transfer), `--variable v@dir` printed a `Failed to open dir: Permission denied` line curl 8.24.0 does not, and a DoH connect timeout said `Resolving timed out`. Already right before this task: `-d`, `--data-urlencode`, `-w` @dir (CGR-069). Fixed through the existing `IDataFileReader.OpensAsUnreadableDirectory` (false on Windows) and, for DoH, in `TcpConnector.ConnectTimeout.cs` (the finding's `DohDnsResolver.cs` is not where the text is made); the `-v` closing line `Failed to connect to <host>:<port> after N ms: Timeout was reached` follows `Connection timeout`, none follows `-m`'s `Resolving timed out`. Decision in ADR-1670. Tests: `Std493DirectoryArgumentTests` (Curl.Cli.UnitTests, both platforms via the platform flag) and `Std498DohConnectTimeoutTests` (Curl.Networking.UnitTests). Gates: Curl.Cli.UnitLibrary and Curl.Networking.UnitLibrary 0 failing members (Networking 100/100, worst CRAP 10). Cli.UnitTests 4675 pass, Networking.UnitTests green, Console.UnitTests 3824 pass.

## Log

- 2026-12-18: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 6274241d ec44a355 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-19: Doing -> Done. STD-493 and STD-498 fixed and pinned per platform; gates green (ADR-1670)
