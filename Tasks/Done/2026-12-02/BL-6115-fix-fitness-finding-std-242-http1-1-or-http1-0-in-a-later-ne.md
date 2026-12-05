---
id: BL-6115
title: Fix fitness finding STD-242: --http1.1 or --http1.0 in a later --next group stops the port reusing the kept-alive connection
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/ConnectionPoolKey.cs, Curl.Networking.UnitLibrary/PoolingConnector.cs, Curl.Networking.UnitLibrary/PoolEntry.cs, Curl.Networking.UnitLibrary/ReusableHttpVersions.cs, Curl.Networking.UnitLibrary/CLAUDE.md, Curl.Networking.UnitTests/PoolingConnectorHttpVersionReuseTests.cs, Curl.Engine.UnitLibrary/OptionGroupConnectionSettings.cs, Curl.Engine.UnitLibrary/HttpVersionMapping.cs, Curl.Engine.UnitLibrary/EngineComposition.Connectors.cs, Curl.Engine.UnitTests/EngineCompositionHttpVersionReuseTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-12-02
---
# BL-6115 — Fix fitness finding STD-242: --http1.1 or --http1.0 in a later --next group stops the port reusing the kept-alive connection

## Goal

STD-242 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: --http1.1 or --http1.0 in a later --next group stops the port reusing the kept-alive connection. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (an extra connection; `%{num_connects}` / `%{local_port}` differ) · **Confidence:** Confirmed (mock and go-httpbin) · **Area:** connection reuse / `--next`, Windows build.
- **Server:** `docker run -d --name httpbin -p 127.0.0.1:24280:8080 mccutchen/go-httpbin:2.26.0`
- **Repro:** `curl -sS -o /dev/null -w "[%{num_connects} %{local_port}]" http://127.0.0.1:24280/get --next --http1.1 -o /dev/null -w "[%{num_connects} %{local_port}]\n" http://127.0.0.1:24280/get`
- **Expected (REF 8.22):** `[1 P][0 P]` — the second transfer reuses the connection on the same local port.
- **Actual (.NET):** `[1 P][1 Q]` — a new connection. About 20 other per-group options (`--no-keepalive`, `--connect-to`, `--interface`, `--cacert`, `--ciphers`, `-4`/`-6`, …) match curl.
- **Likely location:** `Curl.Networking.UnitLibrary/ConnectionPoolKey.cs`: the per-group configuration equality includes the HTTP-version choice, which curl does not compare for HTTP/1.x reuse.
- **Acceptance check:** the repro prints `[1 P][0 P]` with the same port twice.

## Acceptance criteria

- [x] the repro prints `[1 P][0 P]` with the same port twice.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Cause: `OptionGroupConnectionSettings` (Engine) compared the ALPN list the HTTP version offers. Widened `touches` to the files changed; no other task in Doing named any of them.
- Fix and why: ADR-1491. The pool now judges the version a connection speaks (`PoolingConnector.ReusableHttpVersions`).
- Measured: curl 8.22.0 Windows and the built Curl both print `[1 P][0 P]` with the same request lines for none/`--http1.1`/`--http1.0` pairs (`Record-CurlExchange.ps1`). That build has no HTTP/2, so those cases follow `lib/url.c`.
- `dotnet build` clean; all fast tests passed (115 test projects). After the last edit (moving one expression into `OpensAsHttp2`) the Networking tests were rerun: 5045 passed.
- Quality: the run over Networking and Engine found one failing member, `PoolingConnector.OpenAsync` complexity 12, from the new `||`; it is now in `OpensAsHttp2`, so `OpenAsync` has the branches it had before. Coverage was 100/100 on that member. The confirming Networking rerun was stopped for the deadline after 40 minutes without a report.
- Filed BL-6134: `--no-alpn` in a later group still stops reuse (curl reuses).
- Platform: the change and its tests use no paths, OS text or sockets, so Linux and macOS behave the same.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 0099769c 69116afe 3d836d5e.
- 2026-11-28: Doing -> Blocked. Stewart: dark factory run ended in Doing, exit 0; see Z:\repos\Curl.logs\BL-6115-20261128-164837-L6.jsonl
- 2026-12-02: Blocked -> Doing. Criteria at claim: 0099769c 69116afe 3d836d5e.
- 2026-12-02: Doing -> Done. Verified interactively 2026-12-02: fix already on work/dark-factory; solution build clean and its tests pass.
