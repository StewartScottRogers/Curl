---
id: BL-6670
title: Fix fitness finding EXT-199: the plugin protocol drops --oauth2-bearer and -H "Authorization: …" without a message, while it refuses -u
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitTests/FitnessExt199Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6670 â€” Fix fitness finding EXT-199: the plugin protocol drops --oauth2-bearer and -H "Authorization: …" without a message, while it refuses -u

## Goal

EXT-199 from the outside fitness review of 2026-12-10T1200 no longer reproduces: the plugin protocol drops --oauth2-bearer and -H "Authorization: …" without a message, while it refuses -u. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-199`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** plugin protocol (`curl-proto-<scheme>`) · **Platforms:** Windows, Linux
- **Impact:** silent wrong operation (credentials dropped, exit 0).
- **Setup:** a helper `curl-proto-r8ok` on PATH (a `.cmd` wrapping Python on Windows, sh on Linux) that reads `capabilities`, prints `get`, `put` and an empty line, reads the command, and answers `ok` plus a body.
- **Repro:** `curl -sS --oauth2-bearer TOKEN123 r8ok://host/p -w "[%{exitcode}]\n"` and `curl -sS -H "Authorization: Bearer X" r8ok://host/p`
- **Expected:** ADR-1552 refuses `-u` (exit 4) because "a helper cannot be handed" credentials, and refuses a selected proxy (exit 97), so nothing the user asked for is dropped. A bearer token cannot be carried either and should be refused the same way (exit 4, naming `--oauth2-bearer` or the `Authorization` header).
- **Actual:** exit 0; the helper gets only `get r8ok://host/p`. `--netrc-file` credentials are refused with exit 4.
- **Likely location:** `Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs` (the ADR-1552 refusal checks).
- **Acceptance check:** the first repro exits 4 with a message naming `--oauth2-bearer`; a transfer without it still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the first repro exits 4 with a message naming `--oauth2-bearer`; a transfer without it still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitTests/FitnessExt199Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: HelperProtocolHandler.OptionRefusal checked only the proxy and -u. Fix: BearerRefusal refuses a --oauth2-bearer token or an Authorization header (case-insensitive) with exit 4 naming the option, never the token; ADR-1552 addendum. Test: FitnessExt199Tests.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 576f735b eee3ce66 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. plugin protocol refuses --oauth2-bearer and Authorization header with exit 4
