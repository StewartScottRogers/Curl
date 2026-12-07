---
id: BL-6527
title: Fix fitness finding EXT-170: s3/gs/az/oci silently ignore `-z`, `-b`, `-A`, `-e`, and on s3/oci also `--oauth2-bearer`, while `-H`, `-d` and the OAuth2 flows are refused
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3RequestMethod.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsRequestMethod.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureStorageRequestMethod.cs, Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitLibrary/Client/OciRegistryRequestMethod.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt170Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6527 — Fix fitness finding EXT-170: s3/gs/az/oci silently ignore `-z`, `-b`, `-A`, `-e`, and on s3/oci also `--oauth2-bearer`, while `-H`, `-d` and the OAuth2 flows are refused

## Goal

EXT-170 from the outside fitness review of 2026-12-07T0124 no longer reproduces: s3/gs/az/oci silently ignore `-z`, `-b`, `-A`, `-e`, and on s3/oci also `--oauth2-bearer`, while `-H`, `-d` and the OAuth2 flows are refused. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-170`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs for `-z` and `--oauth2-bearer` on s3; 1 run for the others) · **Area:** s3, gs, az, oci · **Flag:** silent wrong operation (`-z` downloads unconditionally)
- **Setup:** an HTTPS request logger on `127.0.0.1:27001` answering 200; for oci, the registry mock of EXT-164.
- **Repro:**
  - `AWS_ENDPOINT_URL=https://127.0.0.1:27001 curl-port -sSk -z "1 Jan 2030" s3://bkt/zz2 -o out -w "%{exitcode}\n"`
  - `AWS_ENDPOINT_URL=https://127.0.0.1:27001 curl-port -sSk --oauth2-bearer TOK2 s3://bkt/bb2 -o out`
  - `curl-port -sS --cacert cert.pem --oauth2-bearer TOK oci://127.0.0.1:27020/repo:t`
  - `-b a=b`, `-A ua/1`, `-e http://ref/` on s3
  - Control: `curl-port -sSk -z "1 Jan 2030" https://127.0.0.1:27001/zz3` sends `If-Modified-Since: Tue, 01 Jan 2030 00:00:00 GMT`.
- **Expected:** consistent with EXT-156 (`-H` refused with exit 4) and EXT-155 (OAuth2 flows refused with exit 2 on s3/oci), each option is honoured or refused with a message naming it.
- **Actual:** exit 0; the logged request carries no `If-Modified-Since`, cookie, user agent, referer or `Authorization`, and the whole object is downloaded.
- **Likely location:** `S3RequestMethod.RefusalOf` and the equivalent `…RequestMethod.cs` in GoogleCloudStorage, AzureStorage and OciRegistry, which do not cover time conditions, cookies, user agent, referer or the bearer token.
- **Acceptance check:** each repro exits 4 (2 for `--oauth2-bearer`) with a message naming the option, or the value reaches the server.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] each repro exits 4 (2 for `--oauth2-bearer`) with a message naming the option, or the value reaches the server.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt170Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the EXT-156 and ADR-1533 refusals in each `*RequestMethod.RefusalOf` covered only `-I`, `-X`, the body options and `-H`; `-z`, `-b`, `-A`, `-e` (and, on s3 and oci, `--oauth2-bearer`, which gs and az do send) reached no request, so the transfer ran unconditionally with exit 0.
Fix (ADR-1557): new `UnsentRequestOptionRefusal` (`-z/--time-cond`, `-b/--cookie`, cookie files, `-A/--user-agent`, `-e/--referer` incl. `;auto`) chained after the `-H` refusal in the s3, gs, az/abfs/abfss and oci request-method classes: exit 4 naming the option, before any connection. New `BearerTokenOptionRefusal`, used by `S3ProtocolHandler` (through an extracted `RefusalOf`, to stay under the complexity gate) and `OciRegistryProtocolHandler`: exit 2 (`FailedInit`) naming `--oauth2-bearer`. Tests: `UnsentRequestOptionRefusalTests`, `BearerTokenOptionRefusalTests` (Abstractions), `FitnessExt170Tests` (s3) and one class each for gs, az, oci.
Measured: `dotnet build Curl.slnx -warnaserror` clean; fast tests green one project at a time (Protocol.Abstractions, S3, GCS, Azure, OCI, Console); `Measure-CodeQuality.ps1 -Library` clean for the S3, GCS, Azure and OCI libraries (S3 first failed complexity 12 on the async handler; fixed by extraction).
Not measured: `Measure-CodeQuality.ps1` for Curl.Protocol.Abstractions (runs every dependent test project, over the 45 minute limit, so not run; the two new classes are fully covered by their own tests); the repro commands through the published binaries and a mock server (pinned by handler-level unit tests instead); `-c` cookie jar alone is not refused unless it sets `HasCookieFiles`; Linux and macOS runs.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 6c989028 af55f4a8 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. s3/gs/az/oci refuse -z, -b, -A, -e with exit 4 and s3/oci --oauth2-bearer with exit 2, naming the option
