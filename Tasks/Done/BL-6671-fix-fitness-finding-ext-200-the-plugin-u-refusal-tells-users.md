---
id: BL-6671
title: Fix fitness finding EXT-200: the plugin -u refusal tells users to put credentials in the URL, and the URL with its password becomes the helper's command-line argument
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitTests/FitnessExt200Tests.cs]
model: opus
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6671 â€” Fix fitness finding EXT-200: the plugin -u refusal tells users to put credentials in the URL, and the URL with its password becomes the helper's command-line argument

## Goal

EXT-200 from the outside fitness review of 2026-12-10T1200 no longer reproduces: the plugin -u refusal tells users to put credentials in the URL, and the URL with its password becomes the helper's command-line argument. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-200`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** plugin protocol · **Platforms:** Windows, Linux
- **Security:** credentials reach the process list, readable by other local users.
- **Setup:** the helper from EXT-199, logging its argv.
- **Repro:** `curl -sS -u bob:s3cret r8ok://host/p` prints `curl: (4) r8ok:// cannot take -u credentials: a curl-proto helper cannot be handed them; put them in the URL if the helper reads them there`. Then `curl -sS "r8ok://bob:URLPASS@host/p"`: the helper's argv is `r8ok://bob:URLPASS@host/p` (also on stdin as `get r8ok://bob:URLPASS@host/p`).
- **Expected:** ADR-1552: "Credentials never go on the helper's command line, where a process list shows them to other users." The refusal must not recommend that route. Pass the URL to the helper without its password (full URL only on stdin), or refuse a URL password like `-u`, and reword the message.
- **Actual:** the message recommends the URL, and the password reaches the helper's argv on both platforms.
- **Likely location:** `Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs` (refusal text and helper start).
- **Acceptance check:** the refusal no longer suggests the URL route; with `r8ok://bob:URLPASS@host/p` the helper's argv does not contain `URLPASS`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the refusal no longer suggests the URL route; with `r8ok://bob:URLPASS@host/p` the helper's argv does not contain `URLPASS`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitTests/FitnessExt200Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `HelperProtocolHandler` started the helper with `context.Url.OriginalString`, password included, and the -u refusal told users to put credentials in the URL.
- Fix: the helper's argument is now the URL with its password taken out (`HelperProtocolHandler.WithoutPassword`); the `get`/`put` line on stdin still carries the whole URL. The -u refusal now reads `<scheme>:// cannot take -u credentials: the curl-proto helper protocol has no channel for them`. ADR-1594 records it; ADR-1552, Plugin.md, the extension description, IHelperProcessStarter and the project CLAUDE.md updated.
- Test: `FitnessExt200Tests` (argv without URLPASS, stdin with it, refusal text, password-stripping cases); `FitnessExt169Tests` now expects the argv without the password. Plugin unit tests 85/85 green.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: cf5956ce 060fab4d 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. helper argv drops the URL password; -u refusal no longer suggests the URL (ADR-1594)
