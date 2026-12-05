---
id: BL-6411
title: Fix fitness finding EXT-145: `--proto` and `--proto-redir` cannot name any extended scheme, so one extended protocol cannot be allowed alone or denied
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineProtocolSet.cs, CommandLine/Cli/Curl.Cli.UnitTests/ProtoNamesExtendedSchemesTests.cs]
requirement: none
created: 2026-12-04
completed:
---
# BL-6411 — Fix fitness finding EXT-145: `--proto` and `--proto-redir` cannot name any extended scheme, so one extended protocol cannot be allowed alone or denied

## Goal

EXT-145 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `--proto` and `--proto-redir` cannot name any extended scheme, so one extended protocol cannot be allowed alone or denied. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-145`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** `--proto` / `--proto-redir` with extended protocols
- **Repro:**
  ```
  curl --proto =s3 s3://b/k            (same for redis, kafka, dns, mqtt5, oci, gs, az, smb)
  curl --proto -smb -u alice:alice smb://127.0.0.1:39641/share/x
  curl --proto =https smb://127.0.0.1:39641/share/x
  ```
- **Expected:** with `CURL_EXTENSIONS=0`, exit 2 is right (ADR-1528). With extensions on, the port should let `--proto` name its own schemes (allow only smb, or deny smb NTLM logins while keeping others), or document that it cannot.
- **Actual (.NET):** the first two print `curl: unrecognized protocol 's3'` / `'smb'` and `option --proto: is badly used here`, exit 2. The third does refuse smb (`Protocol "smb" is disabled`, exit 1), so only the deny-all route works.
- **Likely location:** `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineProtocolSet.cs` (known-scheme list).
- **Acceptance check:** with extensions on, `curl --proto =smb -u alice:alice smb://127.0.0.1:39641/share/hello.txt` downloads, and `curl --proto -smb smb://…` exits 1 with `Protocol "smb" is disabled` — or the help text and docs state the limit.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] with extensions on, `curl --proto =smb -u alice:alice smb://127.0.0.1:39641/share/hello.txt` downloads, and `curl --proto -smb smb://…` exits 1 with `Protocol "smb" is disabled` — or the help text and docs state the limit.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Cli/Curl.Cli.UnitTests/ProtoNamesExtendedSchemesTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
