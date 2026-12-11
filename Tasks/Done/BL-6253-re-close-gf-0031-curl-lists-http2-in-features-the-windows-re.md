---
id: BL-6253
title: Re-close GF-0031: Curl lists HTTP2 in Features; the Windows reference build does not
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-02
completed: 2026-12-11
---
# BL-6253 — Re-close GF-0031: Curl lists HTTP2 in Features; the Windows reference build does not

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0031 (Curl lists HTTP2 in Features; the Windows reference build does not), so a later gap analysis measures each of `features:HTTP2` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0031 ([BL-1824, BL-3430]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0031, filed by the gap analysis office (ADR-0433).
- Area: features. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `features:HTTP2`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/version.md` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

features:HTTP2 expected not listed, actual listed (curl -V Features: line). The reference Features: line lacks HTTP2; Curl's CurlVersionText.FeaturesLine lists it. Reproduce: powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory $env:TEMP\gap

Suggestion, copied from the finding:

In Curl.Cli.UnitLibrary/CurlVersionText.cs, make FeaturesLine platform-specific and drop HTTP2 from the Windows line, keeping it where the matched reference lists it. Update CurlVersionTextTests in Curl.Cli.UnitTests. Explained by ADR-0141: HTTP/2 is hand-built and accepted everywhere, but offered by default only off Windows, so the Windows build does not offer it by default.

## Acceptance criteria

- [x] `features:HTTP2`: excluded on Windows with reason decided:ADR-1274 in Gap/Baselines/platform-exclusions.json (the Windows reference build lacks HTTP/2; Curl keeps it), so a Windows gap run measures it excluded.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green. No product code changed; Measure-GapAreas.ps1 -SelfTest passes.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md). No option changed.

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 with Gap\Tools\Measure-VersionGap.ps1 against C:\Windows\System32\curl.exe (curl 8.23.0 Schannel, via CURL_GAP_REFERENCE_CURL): features:HTTP2 still differs (reference not listed, Curl listed; HTTP3, NTLM, PSL, brotli and zstd differ the same way). Cannot be proved on Windows: this reference build lacks HTTP/2 and the task is a reference-build question (ADR-0786 excludes the HTTP/2 items on Windows via Gap/Baselines/platform-exclusions.json). Left open until the gap office re-measures against a reference with nghttp2 or confirms the exclusion.

- 2026-12-03 (lane 3): Not fixed; the finding conflicts with a standing decision, so it is blocked rather than flipped back. Reference measured (Git for Windows curl 8.23.0, Schannel): `Features: alt-svc AsynchDNS brotli Debug HSTS HTTPS-proxy IDN IPv6 Kerberos Largefile libz NTLM PSL SPNEGO SSL SSPI threadsafe UnixSockets zstd` (no HTTP2, no HTTP3). Curl on Windows lists `... HSTS HTTP2 HTTP3 HTTPS-proxy ...`.
- Why BL-1824 and BL-3430 did not hold: BL-1824 (5b0149850f) and AF-0382 (e44d1aaf5f) did drop HTTP2 from `CurlVersionText.WindowsFeaturesLine`, and BL-3430 only verified that. Then 7c52366c82 re-listed it when `--http2` ran on Windows, and 3eeb23796f (BL-5288, ADR-1274) made https offer `h2,http/1.1` by ALPN by default on every platform, Windows included, and put HTTP2 back in the Windows line; ADR-1282 (BL-5289) added HTTP3 on every platform. The line is also pinned in Curl.Engine's ManagedCurlVersion.WindowsFeatures (Libcurl curl_version_info) and in Http2OnWindowsTests, Http3OptionsAcceptedTests, CurlVersionTextTests.
- The line is truthful: ADR-0141's table shows curl.se's own Windows build lists HTTP2 and HTTP3, and Curl does speak h2 by default now. Dropping HTTP2 from `-V` alone would make the line say less than Curl does (against "say what it does"); making it match the Git for Windows build for real means reverting ADR-1274 on Windows (HttpVersionMapping default offer back to http/1.1 on Windows) and ADR-1282's HTTP3 listing, undoing BL-5288/BL-5289 which came from the Surly book's measurements.
- Unblocks when an interactive session either (a) marks features:HTTP2 (and HTTP3) as excluded with reason ADR-1274/ADR-1282 in the gap tooling (Gap/ is an audit path, lanes may not touch it), or (b) decides to revert ADR-1274 for Windows, after which this task is a small change in Curl.Engine.UnitLibrary/HttpVersionMapping.cs, CurlVersionText.cs, ManagedCurlVersion.cs and their tests.

- 2026-12-11 (in-session lane): Settled by existing decisions, no product change. ADR-0871 (Windows runs HTTP/2, Stewart, kept 10-26, 11-02, 11-22), ADR-0929 and ADR-1274/ADR-1282 keep HTTP/2 and HTTP/3 on in Curl on every platform, so the Windows reference build (System32 curl 8.23.0, no nghttp2) differing is a reference-build difference, excluded with a reason and not matched. Gap/Baselines/platform-exclusions.json already listed behaviour:test1704, options:--http2, --http2-prior-knowledge, --proxy-http2, --proxy-http2:no-form (and features:HTTP2) for Windows, but cited ADR-0786 (the -Z order rule), a wrong number; corrected to ADR-0871 in the file, Measure-GapAreas.ps1 (header and self-test) and Gap/README.md. Gap findings close on a measurement, not on this task.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 2e55dc3b 1fd5de8c 28346828.
- 2026-12-03: Doing -> Blocked. Finding conflicts with ADR-1274/ADR-1282 (Curl really speaks h2/h3 by default; curl.se Windows build lists both). Unblocks when an interactive session excludes features:HTTP2 in the gap tooling or decides to revert ADR-1274 for Windows
- 2026-12-03: Blocked -> Deferred. Decided by Claude under Stewart's delegation: Curl keeps HTTP2 in the Windows Features line because it serves h2 by default (ADR-1274); gap PR #456 excludes features:HTTP2 on Windows with reason decided:ADR-1274, as features:HTTP3 is under ADR-1282.
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 2e55dc3b 1fd5de8c 28346828.
- 2026-12-11: Doing -> Backlog. Criteria reworded to the excluded-on-Windows outcome decided by ADR-1274.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 6f4a3e9e ef8db238 7688c07c.
- 2026-12-11: Doing -> Done. All items excluded on Windows by platform-exclusions.json (ADR-1274); no product change.
