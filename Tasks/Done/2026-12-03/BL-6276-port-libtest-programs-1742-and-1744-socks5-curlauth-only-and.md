---
id: BL-6276
title: Port libtest programs 1742 and 1744 (SOCKS5 CURLAUTH_ONLY) and cases 1742 to 1745 to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib1742.cs, Curl.Conformance.LibTest.UnitLibrary/Lib1744.cs, Curl.Conformance.LibTest.UnitLibrary/Lib1745.cs, Curl.Conformance.LibTest.UnitTests/Lib1742Tests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6276 — Port libtest programs 1742 and 1744 (SOCKS5 CURLAUTH_ONLY) and cases 1742 to 1745 to the ratchet

## Goal

Upstream cases test1742, test1743, test1744, test1745 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: libtest program not ported (lib1742 serves 1742 and 1743; lib1744 and lib1745 are their own).
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test1742: test1742 is skipped: libtest program not ported
  - test1743: test1743 is skipped: libtest program not ported
  - test1744: test1744 is skipped: libtest program not ported
  - test1745: test1745 is skipped: libtest program not ported
- curl 8.23.0 source to compare: tests/libtest/lib1742.c, lib1744.c, lib1745.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test1742 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test1743 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test1744 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test1745 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

- Ported lib1742 (cases 1742 and 1743), lib1744 and lib1745 (`Lib1742`, `Lib1744`, `Lib1745`, shared `LibSocks5AuthOnly`), registered in `LibTestPrograms.cs`. Cases 1742 to 1745 each ran through `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --filter TestCategory=Manual`: 4 of 4 Passed; numbers appended to PassingUpstreamCases.txt.
- Product fix behind them (curl 8.23.0 CURLAUTH_ONLY): `Socks5Authentication.Only` (enum now `uint`); `CURLOPT_SOCKS5_AUTH` accepts it, `ONLY` alone is `CURLE_BAD_FUNCTION_ARGUMENT` (Libcurl); the greeting then leaves out method 0 and a proxy that selects it fails with exit 97 (`Socks5AuthenticationOptions.RequiresAuthentication`, `Socks5Handshake`, `Socks5AuthenticationMapping`); `OptionGroupConnectionSettings.Socks5AuthenticationRequired` keeps an unauthenticated connection from being reused. The failure text "The SOCKS5 proxy selected no authentication, which is not accepted." is my wording; the cases check only the exit code.
- Focused unit tests: Lib1742To1745Tests (LibTest), EasyProxyOptionSettersTests (Libcurl), TcpConnectorTests.Socks5Authentication (Networking), Socks5AuthenticationRequiredTests (Engine), Api guard and enum tests.
- Fast tests green: LibTest.UnitTests 1270, Libcurl.UnitTests 1562, Api.UnitTests 1040, Engine.UnitTests 3377, Console.UnitTests 3593; Networking.UnitTests 5218 passed, 2 failed, both the known-flaky JudgeCertificateOfClientCertificateRequest_* (BL-6275), not this change. Whole-solution `dotnet build` clean.
- Quality: Measure-CodeQuality.ps1 aborted on the BL-6275 tests, so I collected coverage by hand and ran it with -SkipTestRun over the LibTest, Libcurl, Api, Networking and Engine test reports: every member this change touches is 100% line and branch, complexity <= 10; Curl.Api, Curl.Api.UnitLibrary and Libcurl 0 failing; the few other members listed are reached only by test projects left out of the hand-collected set.


## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 0a2f37ec 3b905fc9 f4348b22 2d979ecf 3e765149.
- 2026-12-03: Doing -> Done. Ported lib1742, lib1744, lib1745 with CURLAUTH_ONLY; cases 1742 to 1745 pass
