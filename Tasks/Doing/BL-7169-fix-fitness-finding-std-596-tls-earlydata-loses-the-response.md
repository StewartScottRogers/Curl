---
id: BL-7169
title: Fix fitness finding STD-596: `--tls-earlydata` loses the response when the server closes after it
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/EarlyDataTlsConnection.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7169 — Fix fitness finding STD-596: `--tls-earlydata` loses the response when the server closes after it

## Goal

Finding STD-596 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-596 [Medium] (new): `--tls-earlydata` loses the response when the server closes after it

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Medium, Confirmed, intermittent. Early data. Linux.**
- **Set-up:** nginx, TLS 1.3, `ssl_early_data on`, session tickets on.
- **Repro:** run twice: `curl -q -sS -m 8 --cacert root.pem --ssl-sessions f --tls-earlydata -H "Connection: close" https://localhost:P/`
- **Expected:** 200 every time. The references, given two URLs in one process, always succeed.
- **Actual:** `curl: (35) Recv failure: Broken pipe`, code 000, in 8 of 12 runs; the other 4 sent no early data. With `--http1.0`, 6 of 12. Keep-alive requests and POST work.
- **Source:** the hand-built client's early-data path (ADR-0337); exact class not located.
- **Acceptance:** 20 of 20 runs return 200 with early data sent.

## Acceptance criteria

- [ ] STD-596's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 75a2bdf1 be179a8f 06ae493a c271975f efc6e1b7.
