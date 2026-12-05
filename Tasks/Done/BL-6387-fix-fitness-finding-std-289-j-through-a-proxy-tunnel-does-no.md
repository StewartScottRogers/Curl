---
id: BL-6387
title: Fix fitness finding STD-289: `-J` through a proxy tunnel does not suppress the CONNECT response: the download fails with exit 23 under the wrong name, and `-D` gets the CONNECT headers
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptionTable.cs, CommandLine/Cli/Curl.Cli.UnitTests/RemoteHeaderNameSuppressesConnectHeadersTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6387 — Fix fitness finding STD-289: `-J` through a proxy tunnel does not suppress the CONNECT response: the download fails with exit 23 under the wrong name, and `-D` gets the CONNECT headers

## Goal

STD-289 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `-J` through a proxy tunnel does not suppress the CONNECT response: the download fails with exit 23 under the wrong name, and `-D` gets the CONNECT headers. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-289`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (a common `-OJ` download through a proxy fails) · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** `-J` with proxies; a curl 8.23.0 change ("getparam: switch off CONNECT headers when using -J")
- **Servers:** `gogost/gost:3.3.3 -L http://:8080` published on `127.0.0.1:39323`; wiremock (network alias `wm`) with `GET /cd` → `Content-Disposition: attachment; filename=cd.txt`, body `payload`; go-httpbin (alias `httpbin`) on the same Docker network.
- **Repro:**
  ```
  (a) curl -sS -k --ssl-no-revoke -x http://127.0.0.1:39323 -OJ -i https://wm:8443/cd
  (b) curl -sS -x http://127.0.0.1:39323 -p -OJ -i "http://httpbin:8080/response-headers?Content-Disposition=attachment%3B%20filename%3Dcd.txt"
  (c) as (a) with -OJ -D hd.txt instead of -i
  ```
- **Expected (REF1 8.23.0):** (a) and (b) write `cd.txt` starting `HTTP/1.1 200 OK`, exit 0; (c) `hd.txt` has no `HTTP/1.1 200 Connection established` block.
- **Actual (.NET, Windows and Linux):** (a)/(b) write a file named after the URL (`cd` / `response-headers`) holding only `HTTP/1.1 200 Connection established` / `Proxy-Agent: gost/3.0`, then `curl: (23) client returned ERROR on write of 50 bytes`, exit 23, no `cd.txt`; (c) the CONNECT block is written first. Git curl 8.22.0 behaves like the port (an 8.23.0 change missed).
- **Likely location:** `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptionTable.cs`: the `-J` (`remote-header-name`) handler should also set `SuppressConnectHeaders`, as 8.23.0's getparam does.
- **Acceptance check:** (a) and (b) create `cd.txt` and exit 0; (c) `hd.txt` has no CONNECT lines.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] (a) and (b) create `cd.txt` and exit 0; (c) `hd.txt` has no CONNECT lines.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Cli/Curl.Cli.UnitTests/RemoteHeaderNameSuppressesConnectHeadersTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 9afa73ef c7928be1 06ae493a 1e5edaba efc6e1b7.
- 2026-12-05: curl 8.23.0 measured with `--libcurl`: `-J` sets CURLOPT_SUPPRESS_CONNECT_HEADERS 1; `--no-remote-header-name` clears it (also after `--suppress-connect-headers`); `-J --no-suppress-connect-headers` leaves it off, the reverse order on. Parser now does the same (SetRemoteHeaderName). Repro against a PowerShell loopback CONNECT proxy, curl 8.23.0 and Curl.Console side by side: `-sS -p -OJ -i` writes cd.txt starting `HTTP/1.1 200 OK`, exit 0, both; `-OJ -D hd.txt` has no CONNECT block, both. `--ai-help` is upstream's own text and says nothing about CONNECT headers, so it stays right.
- 2026-12-05: Doing -> Done. -J now sets suppress-connect-headers as curl 8.23.0 does; repro matches curl
