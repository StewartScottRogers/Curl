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
completed:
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

- [ ] each repro exits 4 (2 for `--oauth2-bearer`) with a message naming the option, or the value reaches the server.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt170Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 6c989028 af55f4a8 06ae493a efc6e1b7.
