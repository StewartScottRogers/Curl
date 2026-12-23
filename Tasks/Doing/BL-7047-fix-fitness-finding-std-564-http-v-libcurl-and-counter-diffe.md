---
id: BL-7047
title: Fix fitness finding STD-564: HTTP -v, --libcurl and counter differences
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/LibcurlSourceCode.ProtocolOptions.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SetupFilterTraceEvents.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-7047 — Fix fitness finding STD-564: HTTP -v, --libcurl and counter differences

## Goal

Finding STD-564 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-564: `-v`, `--libcurl` and counter differences

- **Severity:** Low. **Confidence:** Confirmed. **Platform:** both unless noted. Exit codes are equal.
- **Truncated compressed body.** `curl -sS --compressed URL/ URL/b -w "%{num_connects} %{exitcode}|"`: curl prints `1 61|0 0|`, the port `1 61|1 0|`. curl reuses the connection. `-v` also lacks `* Gzip stream ended before completion`.
- **Broken CONNECT reply head** (cut-off header, NUL byte, oversize). curl shows the received header lines and sets `%{http_connect}`; the port shows none and prints `000`.
- **Rejected Basic on CONNECT.** The port adds `* Ignore N bytes of response-body`.
- **Missing lines:** `* Carriage return found in header`, `* Could not find host ... in the nr file; using defaults` (after a redirect to a URL with credentials), and `* Ignoring duplicate digest auth header.`
- **`--libcurl`:** lacks `CURLOPT_SSH_KNOWNHOSTS`.
- **`-vv`:** prints `[SETUP] added`, and lacks 8.24.0's `[SETUP] query ALPN` and `[SETUP] using HTTP/1.x`.
- **Linux:** the "from" address of a refused connection shows `0.0.0.0` where curl shows `127.0.0.1`.
- **Acceptance:** `-v` output equals curl 8.24.0 for each case, and the truncated-body case reuses the connection.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

The review of 2026-12-23T0615, run against `23b14fca0e` (`v0.4.0-preview.30`), found it again. Its newer wording, verbatim, wins where the two differ:

### Newer wording: STD-564 [Low] (NOT FIXED): `-v`, `--libcurl` and counter differences

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Low, Confirmed, Windows and Linux unless noted. Acceptance: output equals curl 8.24.0 in each case.
- **Cut-off gzip body:** `curl --compressed U/ U/b -w "%{num_connects} %{exitcode}|"` gives `1 61|0 0|` in curl and `1 61|1 0|` in the port. The `-v` line about the gzip stream ending early is missing.
- **CONNECT reply head with a NUL byte:** `%{http_connect}` is `200` in curl and `000` in the port.
- **Rejected Basic on CONNECT:** the port adds `* Ignore 4 bytes of response-body`.
- **Missing lines:** `* Carriage return found in header`, and a netrc line after a redirect to a URL with a user name.
- **`--libcurl`:** lacks `CURLOPT_SSH_KNOWNHOSTS`, and `CURLOPT_TIMEVALUE_LARGE` for `-z 2020-01-01`. `CURLOPT_HSTS` is in a different position.
- **`-vv`:** prints `[SETUP] added`; lacks `[SETUP] query ALPN` and `[SETUP] using HTTP/1.x`.
- **Linux:** a refused connection shows `from 0.0.0.0 port 0` instead of the real address and port.
- The duplicate-digest line did not differ in my test. The cut-off and oversize CONNECT heads were not retested.

## Acceptance criteria

- [ ] STD-564's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 4a0ef8da be179a8f 06ae493a c271975f efc6e1b7.
