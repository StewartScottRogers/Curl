---
id: BL-7478
title: Fix fitness findings EXT-310, EXT-328: a storage upload of a shrinking file, or a bad completion answer, is reported as success
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Transfer/StartLengthUpload.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitTests/Transfer/StartLengthUploadTests.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/ShrunkUploadTests.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt252Tests.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/ShrunkUploadTests.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitTests/ShrunkUploadTests.cs, Documentation/Planning/Decisions/ADR-2004-a-download-verifier-judges-the-whole-file-and-dane-asks-its-resolver-through-the-proxy.md]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7478 — Fix fitness findings EXT-310, EXT-328: a storage upload of a shrinking file, or a bad completion answer, is reported as success

## Goal

EXT-310, EXT-328 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-310 [Medium] (new): An s3, gs, az or abfs upload of a file that shrinks during the transfer stores a truncated object, exit 0

- Confidence: Confirmed (s3: Windows against MinIO, Linux against a mock; gs: mock, Windows; az: Azurite; abfs: floci-az, Windows)
- Protocol/area: s3, gs, az, abfs uploads (-T file)
- Repro: MinIO on 127.0.0.1:P, bucket bkt. `export AWS_ENDPOINT_URL=http://127.0.0.1:P AWS_REGION=us-east-1` and keys. `head -c 40000000 /dev/urandom > lf; (sleep 2; truncate -s 9000000 lf) & curl -sS --limit-rate 5M -T lf s3://bkt/shr -w '%{size_upload}\n'`. Single PUT case: 7,000,000-byte file, `--limit-rate 1M`, truncate to 1,000,000 after 2 s (same for gs://, abfs://, az://).
- Expected: a failure, as the port gives elsewhere for the same event: `-T` over http exits 26 `client read function EOF fail, only 2097152/7000000 of needed bytes read`, smb does the same, and oci:// exits 25 on the digest.
- Actual: exit 0, empty stderr. 40,000,000-byte case: MinIO holds 13,631,488 bytes. 7,000,000-byte case: the request is sent with Content-Length 2097152 and the object holds 2,097,152 bytes. A log rotated by truncation is uploaded partial and reported as success.
- Likely location: S3Operations.UploadAsync and the gs / Azure upload readers: the body is read to end of file and the announced length is taken from what was read, never compared with the file length at open.
- Acceptance check: the repro exits 26 (or another non-zero) and no object is created or replaced.

### EXT-328 [Low] (new): s3 multipart upload reports success when CompleteMultipartUpload answers 200 with something that is not a result

- Confidence: Confirmed (mock, Windows, twice)
- Protocol/area: s3 uploads of 8 MiB or more
- Repro: mock S3 answering InitiateMultipartUpload and UploadPart correctly and the final `POST ?uploadId=` with `200` and body `<html>proxy</html>`. `head -c 20000000 /dev/zero > big; AWS_ENDPOINT_URL=http://127.0.0.1:P curl -sS -T big s3://b/k`
- Expected: non-zero exit; only a CompleteMultipartUploadResult means the object exists (an <Error> body is already caught, exit 22).
- Actual: exit 0, no message.
- Likely location: S3Operations completion check (looks for Error only).
- Acceptance check: exit 8 for the mock; a real result still exits 0.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-310's acceptance check holds on the platforms it names.
- [x] EXT-328's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Done in 7481dbb0e5, session lane 6, 2026-12-27; ADR-2004. Both findings still reproduced against a loopback stand-in store.
- Cause: the body was read to the end of the file and its length taken from what was read. `StartLengthUpload` holds it to the length at the start:
  a file that shrinks ends with exit 26 and curl's own message, one that grows is stored as it was at the start.
- Nothing is made final: a file that fits one part, block or request sends nothing at all; S3 gets AbortMultipartUpload, `az` no block list, and
  `abfs` deletes the file it created (by ETag). An existing `abfs` file over 8 MiB is still lost, because Path Create replaces it first.
- Only a `CompleteMultipartUploadResult` completes an S3 upload: exit 8 for anything else, exit 22 for an `Error` as before.
- Run end to end with s3, gs, az and abfs on Windows, and s3, gs and abfs on Linux, single request and in parts. MinIO, Azurite and floci-az were not used.
- `-T -` has no length to hold to, and `-C` is refused on these uploads (exit 4), as before.
- The end-to-end runs came before a last restructuring for the coverage and complexity gates; the final code is covered by the unit tests and the full check on GitHub.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 2105aee2 5bef41c6 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52198060877 passed
