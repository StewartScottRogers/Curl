---
id: BL-7027
title: Fix fitness finding EXT-245: `oci://` never answers a 401 that offers Basic before Bearer
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitLibrary/Auth/OciBearerChallengeParser.cs, Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitLibrary/Client/OciRegistrySession.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7027 — Fix fitness finding EXT-245: `oci://` never answers a 401 that offers Basic before Bearer

## Goal

Finding EXT-245 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-245: `oci://` never answers a 401 that offers Basic before Bearer

- **Severity / confidence:** Medium, Confirmed (mock registry over TLS).
- Repro: the registry answers 401 with `WWW-Authenticate: Basic realm="r"` and then `WWW-Authenticate: Bearer realm="https://127.0.0.1:P/token",service="r",scope="repository:two:pull"`; `curl -u u:p oci://127.0.0.1:P/two:latest`. A single combined header line behaves the same.
- Expected (help): "a 401 is answered with the registry's Bearer token".
- Actual: exit 67, `The requested URL returned error: 401 (UNAUTHORIZED: auth)`; no token request is made. With Bearer alone it works.
- Source: `Extended/Protocols/OciRegistry/.../Auth/OciBearerChallengeParser.cs` and `OciRegistrySession.cs`.
- Acceptance: the token endpoint is asked and the manifest arrives, exit 0.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-245's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in f1ee79f123. Cause: only the first WWW-Authenticate field was read, and only its first challenge. Now every field is read and the Bearer challenge is found anywhere in a field's challenge list. OciRegistry unit tests 263 passed; library inside the four gates. dotnet format reports only import ordering in files this task did not change. No ADR.

Checked 2026-12-22 (lane 5): Curl.Conformance.Extended.UnitTests, not run before this task's push, built and passed on 962cf5f0ba (which holds the change): 1749 passed, 1 skipped, 0 failed. Nothing to fix.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: a524c7d2 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
