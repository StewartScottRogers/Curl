---
id: BL-7181
title: Fix fitness finding EXT-284: `oci://` cannot push a blob the registry already has when the registry redirects blob requests
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitLibrary, Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitTests/FitnessExt284Tests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7181 — Fix fitness finding EXT-284: `oci://` cannot push a blob the registry already has when the registry redirects blob requests

## Goal

Finding EXT-284 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-284 [Medium] (new): `oci://` cannot push a blob the registry already has when the registry redirects blob requests

- **Severity / confidence:** Medium (re-pushing an existing layer fails). Confirmed on a real registry and a mock. Windows only.
- **Set-up:** `registry:2.8.3` over TLS on P with the `s3` storage driver on MinIO. It redirects blob requests to storage by default.
- **Repro:** run twice: `curl -k -T blob oci://127.0.0.1:P/team/app@sha256:<digest of blob>`
- **Expected:** help says a push is "skipped when the registry has it" and a redirect is followed. The second push exits 0.
- **Actual:** first push exit 0. Second: `curl: (22) The requested URL returned error: 307`. An independent `HEAD /v2/team/app/blobs/<digest>` also gets 307 to storage. With the filesystem driver the second push exits 0.
- **Likely source:** `OciPushFlow.PushBlobAsync` treats any HEAD status other than 200 or 404 as an error.
- **Acceptance:** the second push exits 0 and a pull returns the same bytes.

## Acceptance criteria

- [x] EXT-284's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-23, lane 6: fixed. Cause: `OciPushFlow` took any blob `HEAD` status other than 200 or 404 as an error, so the 307 a registry answers for a blob kept in object storage was exit 22. A push now follows it, and a 307 or 308 of its `POST` or `PUT` too; the redirect follower is shared with pulls (`OciRedirectFollower`). The token goes only to the registry's origin, and only the registry's own 401 is answered with `-u` (ADR-1875).
- Tests: `FitnessExt284Tests`, 8 of which failed without the fix. OciRegistry 285, Composition 90, Extended conformance 1751 (1 skipped), Console 3949 (42 skipped), all passed.
- Acceptance measured on Windows 2026-12-23 with the built curl (`dotnet run`), after Stewart's approval relayed by the coordinator: against a loopback TLS mock that answers a stored blob's `HEAD` and `GET` with a 307 to a second port, as `registry:2.8.3` with `s3` storage does: both `-k -T blob` pushes exit 0 and the pull returns the same bytes. No real registry or MinIO was run.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d37a2b4d be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
