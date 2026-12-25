---
id: BL-7100
title: Five Curl.Core IDN tests fail on Linux under the POSIX locale
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitTests/Utf8LocaleForTests.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7100 — Five Curl.Core IDN tests fail on Linux under the POSIX locale

## Goal

Curl.Core.UnitTests passes on Linux whatever the locale, or the locale dependence is documented where a test states it.

## Context

Measured on 2026-12-22 during BL-6996 in mcr.microsoft.com/dotnet/sdk:10.0: with no LANG set, TrySelect_PunycodeEntryForIdnHost_ConnectsDirectly, TrySelect_UnicodeEntryForIdnHost_StillUsesProxy and three FollowAsync_*LocationHost* tests fail; with LANG=C.UTF-8 and LC_ALL=C.UTF-8 all 2216 pass. Whether the product or the test should change was not looked at; measure real curl under the POSIX locale first.

## Acceptance criteria

- [x] The five tests pass on Linux with LANG unset, or are pinned to the locale behaviour measured from curl.

## Notes

Reproduced on WSL Ubuntu with no locale set: 6 failures (the five, and `IpfsGatewayRewriterTests` for `ipfs://cé/x` since BL-7115). curl 8.18.0 there exits 3 for an IDN `--noproxy` URL and a `Location` under `LC_ALL=POSIX` and with no locale (8.24.0 has no Linux build here), and Curl refuses the host the same way (CGR-238), so the product is unchanged: `Utf8LocaleForTests` gives the assembly `LC_ALL=C.UTF-8`. After it: 2253 passed, 26 skipped, 0 failed on Linux with no locale; 2263 passed on Windows.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 3874a45f.
- 2026-12-23: Doing -> Done. CI run 51310824410 passed on Windows, Linux and quality; macOS tests are skipped
