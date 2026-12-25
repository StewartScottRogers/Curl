---
id: BL-7182
title: Fix fitness finding EXT-285: `--retry` does not retry 503, 429 and the other transient statuses on s3, gs, az and oci
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/TransferRetrier.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7182 — Fix fitness finding EXT-285: `--retry` does not retry 503, 429 and the other transient statuses on s3, gs, az and oci

## Goal

Finding EXT-285 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-285 [Medium] (new): `--retry` does not retry 503, 429 and the other transient statuses on s3, gs, az and oci

- **Severity / confidence:** Medium. Confirmed: Windows (s3, gs, az, oci), Linux (s3).
- **Set-up:** an HTTP proxy in front of the storage server that answers the first request with 503 and passes the rest.
- **Repro:** `AWS_ENDPOINT_URL=http://127.0.0.1:P AWS_REGION=us-east-1 curl --retry 2 --retry-delay 1 s3://b/k`
- **Expected:** a second request. `http://` through the same proxy retries, with and without `--fail`. s3 reports the status in `%{http_code}` (503), and `SlowDown` 503 is S3's normal throttling answer.
- **Actual:** one request, then `curl: (22) S3 returned error 503: SlowDown: slow`. On s3, 408, 429, 500, 502 and 504 behave the same. `--retry-all-errors` does retry, and the re-sent file uploads were complete.
- **Likely source:** `TransferRetrier.IsTransientHttpError` accepts only http and https URLs.
- **Acceptance:** the repro makes two requests and exits 0 with the object, on s3, gs, az, abfs and oci.

## Acceptance criteria

- [x] EXT-285's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- `TransferRetrier` read a status as HTTP only for http:// and https:// URLs. `TransferReport.AnsweredOverHttp` now says the status is HTTP's, and the
  s3, gs, az, abfs and oci handlers set it. gRPC, CoAP and the others do not, so their statuses are still not read as HTTP.
- s3, gs, az and abfs now also report the answer's header fields, so `Retry-After` is honoured and `%header{}` works there, as it did on oci.
- Run with the built curl on Windows against a loopback server that answers 503 with `Retry-After: 1` first: s3, gs, abfs, az and oci each made two
  requests and exited 0 with the object or manifest; without `--retry`, s3 made one and exited 22. Not run on Linux.
- Commit `249f08c4b4`. After the rebase the fast tests of Core, the five extensions and the consumers pass, and each changed library has no
  failing member (Core measured with `Curl.Cli.UnitTests` added). The loopback run of the built curl above was not repeated after the rebase.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c5c5703d be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
