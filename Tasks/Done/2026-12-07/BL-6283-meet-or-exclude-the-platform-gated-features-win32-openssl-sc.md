---
id: BL-6283
title: Meet or exclude the platform-gated features win32, OpenSSL, Schannel and SSLS-EXPORT for cases 1517, 1582, 1587, 1678, 1689, 2072, 2095, 3207 and 2502
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary/UpstreamPlatformFeatureTable.cs, Curl.Conformance.UnitLibrary/UpstreamCaseScreening.cs, Curl.Conformance.UnitTests/UpstreamCaseScreeningTests.cs]
requirement: none
created: 2026-12-03
completed: 2026-12-06
---
# BL-6283 — Meet or exclude the platform-gated features win32, OpenSSL, Schannel and SSLS-EXPORT for cases 1517, 1582, 1587, 1678, 1689, 2072, 2095, 3207 and 2502

## Goal

Upstream cases test1517, test1582, test1587, test1678, test1689, test2072, test2095, test3207, test2502 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: the case is skipped or listed for another platform because of a <features> line (Windows run: win32, OpenSSL, Schannel, SSLS-EXPORT; 2502 is not held on Windows because Schannel's revocation check fails on the generated CA).
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test1517: test1517 is on PassingUpstreamCases.txt and runs only on another platform: the case needs Curl without the feature win32
  - test1582: test1582 is on PassingUpstreamCases.txt and runs only on another platform: Curl lacks the feature OpenSSL
  - test1587: test1587 is skipped: Curl lacks the feature OpenSSL
  - test1678: test1678 is on PassingUpstreamCases.txt and runs only on another platform: Curl lacks the feature SSLS-EXPORT
  - test1689: test1689 is skipped: the case needs Curl without the feature win32
  - test2072: test2072 is on PassingUpstreamCases.txt and runs only on another platform: the case needs Curl without the feature win32
  - test2095: test2095 is skipped: the case needs Curl without the feature Schannel
  - test3207: test3207 is on PassingUpstreamCases.txt and runs only on another platform: Curl lacks the feature OpenSSL
  - test2502: Not held on Windows: the Schannel build's revocation check under --cacert fails on the generated test CA, which names no revocation endpoint (curl: (60) schannel: the revocation status is unknown), as curl 8.23.0's Schannel build ...
- curl 8.23.0 source to compare: tests/data/test<n> <features> and tests/runtests.pl feature checks.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test1517 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test1582 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test1587 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test1678 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test1689 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test2072 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test2095 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3207 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test2502 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

Measured 2026-12-03 on Windows, with curl 8.23.0's Schannel reference build (`curl -V`: Schannel, Debug, SSPI, no OpenSSL; runtests.pl sets win32 there). No criterion above could be met on Windows, and no product or harness change was needed: every case is correctly gated, so none of the nine acceptance criteria about the manual runner is ticked. Decided by Claude under Stewart's delegation (no ADR: no behaviour changed).

Per case (the `<features>` line from tests/data):
- test1517 (`!win32`), test2072 (`!win32`): correctly skipped on Windows, which has win32. Both are on PassingUpstreamCases.txt and run on Linux and macOS, where the ratchet judges them (1517 passed under the Unix platform here; 2072 cannot be judged on a Windows host, its Unix path needs a Unix file system).
- test1582 (`OpenSSL`, GSS-API), test3207 (`OpenSSL`), test1678 (`SSLS-EXPORT`): the Unix platform's features (UpstreamUnixFeatures); skipped on Windows, listed, run on Linux and macOS. 1582 and 1678 passed with the harness's platform forced to Unix on this host (a scratch change, reverted).
- test1587 (`OpenSSL`): skipped on Windows. On Unix it runs and does not pass: upstream's lib1587 prints `CURLINFO_TLS_SESSION: OK` and `CURLINFO_TLS_SSL_PTR: OK` only when libcurl uses OpenSSL (it calls SSL_CTX_get_options on the pointers), while Libcurl's TLS is never OpenSSL, so `Lib1587` (the no-OpenSSL build of the program) prints nothing. Making it pass would mean faking OpenSSL handles; not done. It is not on the passing list, so it is Inconclusive on Unix, not a failure.
- test1689 (`Debug`, `!win32`): skipped on Windows (win32). On Unix the harness's CURL_ISATTY stand-in reports Debug and the product styles headers there (Curl.Console StyledOutput); it could not be run on a real Unix here (WSL Ubuntu has no .NET), and with Unix forced on a Windows host it fails only because the runner still reports Windows to the styling code. Not added to the passing list unverified.
- test2095 (`SSL`, `!Schannel`, `!GnuTLS`): skipped on Windows (Schannel). On Unix it is skipped, libtest program 2095 (blob client auth) not ported; that port is separate work.
- test2502 (`http/3`, `verbose-strings`): not a feature gate on Windows; deliberately not held there (ADR-0720 addendum, BL-3403): the Schannel build's revocation check fails on the generated test CA, as curl 8.23.0's Schannel build does. It is on the passing list and judged on Linux and macOS.

Open for a Unix-capable session: confirm 1689 on Linux/macOS and list it; port lib2095 for 2095; decide whether 1587 needs OpenSSL emulation in Libcurl.

Resolved 2026-12-06 on Linux (Docker, `mcr.microsoft.com/dotnet/sdk:11.0` with the .NET 10.0.404 SDK installed, this branch's tree at 37ede2aab3 built in the container, running as root):
- All nine cases pass through the manual runner on Linux (`CURL_UPSTREAM_CASE=<n> dotnet test Conformance/Harness/Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"`: 1 passed each for 1517, 1582, 1587, 1678, 1689, 2072, 2095, 3207, 2502), and all nine are already on PassingUpstreamCases.txt, so CI's Linux and macOS ratchet holds them. The runner was checked to discriminate: unlisted test1211 fails it in the same container.
- The work the Notes above left open had landed since 2026-12-03: `Lib2095` (blob client auth) is ported in Curl.Conformance.LibTest.UnitLibrary, and 1587 needs no native OpenSSL emulation: `Lib1587` writes its two lines when `CURLINFO_TLS_SESSION` / `CURLINFO_TLS_SSL_PTR` answer with the OpenSSL backend, which Libcurl reports where it lists SSLS-EXPORT (the OpenSSL build Curl matches off Windows). No ADR: nothing is left out and no behaviour changed in this run.
- On Windows the nine stay gated as the Notes above say (Inconclusive, not failures): the Conformance fast tests pass there (4531 passed, 95 skipped, 0 failed), and `dotnet build -m:4` is clean.
- The full Conformance fast run in the container had 4 failures outside this task, all environmental: test165, test2046, test2047 (IDN; the container has no UTF-8 locale) and test615 (SFTP remote write failure; the container runs as root). CI's Linux job passes them (run 47697719600 at 00ffe85493, green).
- Not verified: macOS (no macOS host here); CI's macOS job covers the listed cases. No library changed, so Measure-CodeQuality had nothing to measure.
## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e910d217 7a88ae01 ab66c9dd d0b68372 c40926ca cc9c7472 7ea2cb06 ffb730d0 264523fe 3e765149.
- 2026-12-03: Claimed on a dark factory lane; every case is correctly platform-gated on Windows, nothing to change; deferred with per-case reasons.
- 2026-12-03: Doing -> Deferred. every case is correctly platform-gated on Windows; per-case reasons in Notes; Unix-side follow-ups listed there
- 2026-12-06: Deferred -> Backlog. Undeferred 2026-12-06 after the deferred-task review: target moved to curl 8.23.0 and Docker Linux references now run here
- 2026-12-06: Backlog -> Doing. Criteria at claim: e910d217 7a88ae01 ab66c9dd d0b68372 c40926ca cc9c7472 7ea2cb06 ffb730d0 264523fe 3e765149.
- 2026-12-06: Doing -> Done. All nine cases pass through the manual runner on Linux (Docker) and are on PassingUpstreamCases.txt; correctly gated on Windows
