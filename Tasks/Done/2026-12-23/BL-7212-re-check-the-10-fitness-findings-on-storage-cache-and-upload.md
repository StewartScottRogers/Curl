---
id: BL-7212
title: Re-check the 10 fitness findings on storage, cache and upload extensions fixed since preview.30
priority: Normal
assignee: Claude
pipeline: direct
depends-on: [BL-7038]
touches: [Documentation/Known-Upstream-Curl-Defects.md]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7212 — Re-check the 10 fitness findings on storage, cache and upload extensions fixed since preview.30

## Goal

The 10 findings below no longer reproduce in a build of the current branch when the reviewer's own steps are run.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). The review tested `v0.4.0-preview.30`. Tasks closed since then, and the ones this task depends on, fix these findings, but only a run of the reviewer's steps shows that nothing in them was missed: some say more than the finding the fix was written from. EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

`P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The review's evidence for each:

| ID | Status in preview.30 | Evidence |
| --- | --- | --- |
| EXT-240 | High | `--resumable-upload` reports success when the server stored only part of the file |
| EXT-241 | PARTLY FIXED | Windows, Linux; Now exits 22 instead of 0, but still sends one oversized PATCH |
| EXT-242 | Medium | a `--cache-dir` hit ignores `-f` and `--max-filesize` |
| EXT-243 | Medium | `--cache-dir` mixes `--compressed` and plain requests, writing raw gzip bytes |
| EXT-244 | Medium | on Windows, `--webdav-sync` loses one of two names that differ only by case |
| EXT-245 | NOT FIXED | Windows; Basic before Bearer, in two header lines or one combined line: exit 67, no token request. Backlog BL-7027 is open. |
| EXT-252 | NOT FIXED | Linux; For an 83,886,080,001-byte file, every part sent is still 8,388,608 bytes and nothing is refused up front. I stopped after 37 parts and did not repeat the 78 GiB run. |
| EXT-253 | Low | the storage schemes ignore `--max-filesize` |
| EXT-258 | NOT FIXED | Windows; Same-origin 307: the second request has no `Authorization`, exit 67. |
| EXT-260 | NOT FIXED (a and b) | Windows, Linux; a: `413 20000`. b: exit 52 |

The findings, verbatim:

### EXT-240 [High] (NOT FIXED): `--resumable-upload` treats a 2xx append with a smaller offset as complete

- **Severity / confidence:** High (raised from Medium: half the file is lost with exit 0). Confirmed with tus and IETF mocks. **Platforms:** Windows, Linux.
- **Repro:** a server whose first PATCH stores 10000 of 20000 bytes and answers 204 with `Upload-Offset: 10000` (IETF: also `Upload-Complete: ?0`). `curl -sS --resumable-upload -T f20k http://127.0.0.1:P/files -w '%{http_code} %{size_upload}\n'`
- **Expected:** continue from 10000, or fail.
- **Actual:** `204 20000`, exit 0, one PATCH, 10000 bytes stored.
- **Source:** `ResumableUploadFlow.UploadAsync`: `LeavesUploadIncomplete = !last.IsSuccess`.
- **Acceptance:** 20000 bytes stored, or a non-zero exit.
- **Second check by the orchestrator:** the tus case was reproduced twice on Windows and twice on Linux with a separate mock. The IETF-draft case rests on the reviewer.

### EXT-241 [Medium] (PARTLY FIXED): The IETF upload ignores `Upload-Limit: max-append-size`

- **Severity / confidence:** Medium, Confirmed (mock). **Platforms:** Windows, Linux.
- **Repro:** OPTIONS states `Upload-Limit: max-append-size=1000`. `curl -sS --resumable-upload -T f3k http://127.0.0.1:P/files` (3000 bytes)
- **Expected:** appends of at most 1000 bytes.
- **Actual:** one 3000-byte PATCH, answered 413. Now `curl: (22) The upload is incomplete: the server answered PATCH with 413.` (it was exit 0). Nothing is stored, so uploads to such a server cannot work.
- **Source:** `ResumableUploadTransferHook.OffersIetfDraft`, `ResumableUploadFlow`.
- **Acceptance:** three appends, 3000 bytes stored, exit 0.

### EXT-242 [Medium] (NOT FIXED): A `--cache-dir` hit ignores `-f`, `--fail-with-body` and `--max-filesize`

- **Severity / confidence:** Medium, Confirmed.
- **Repro:** a 404 with `Cache-Control: max-age=600`. `curl -s --cache-dir c URL`, then `curl -sS -f --cache-dir c URL`.
- **Expected:** exit 22, as without the cache.
- **Actual:** the body, exit 0. `--fail-with-body` also exits 0, and `--max-filesize 3` on a cached 5-byte body prints it, exit 0. A cached 503 answers every `--retry` attempt.
- **Source:** `HttpCacheTransferHook.Answered` always returns success.
- **Acceptance:** exit 22, 22 and 63.

### EXT-243 [Medium] (NOT FIXED): `--cache-dir` does not separate `--compressed` requests

- **Severity / confidence:** Medium, Confirmed.
- **Repro:** a resource sent with `Content-Encoding: gzip` and `max-age=600`. `curl -s --cache-dir c URL -o a; curl -s --compressed --cache-dir c URL -o b`
- **Expected:** `b` is decoded.
- **Actual:** `b` starts `1f 8b 08`, exit 0. In the reverse order the plain request gets decoded text.
- **Source:** `CacheableRequest.CredentialMaterialOf` and `CacheKey`.
- **Acceptance:** `b` equals an uncached `--compressed` download.

### EXT-244 [Medium] (NOT FIXED): `--webdav-sync` on Windows loses members whose names differ only by case

- **Severity / confidence:** Medium, Confirmed, Windows only.
- **Repro:** dufs with `dir/A.txt` (`UPPER`) and `dir/a.txt` (`lower`). `curl --webdav-sync sy http://127.0.0.1:P/dir/`, twice.
- **Expected:** both contents, or an error naming the collision.
- **Actual:** both "downloaded", then both "current", exit 0; one file, `UPPER`. Sub-collections `D/` and `d/` merge into one folder, and `D/f` is overwritten by `d/f`.
- **Source:** `WebDavSyncPlanner.cs`.
- **Acceptance:** a non-zero exit naming both members, for files and folders.

### EXT-245 [Medium] (NOT FIXED): `oci://` never answers a 401 that offers Basic before Bearer

- **Severity / confidence:** Medium, Confirmed (TLS mock, Windows).
- **Repro:** the registry answers 401 with `WWW-Authenticate: Basic realm="r"`, then `WWW-Authenticate: Bearer realm="https://127.0.0.1:P/token",service="r",scope="repository:two:pull"`. Run `curl -k -u u:p oci://127.0.0.1:P/two:latest`. One combined header line behaves the same.
- **Expected:** help: "a 401 is answered with the registry's Bearer token".
- **Actual:** exit 67, `The requested URL returned error: 401`, no token request. Bearer alone works.
- **Likely source:** `OciBearerChallengeParser.Parse` accepts only a value starting with `Bearer`; `OciRegistrySession.TokenRequest` reads one header.
- **Acceptance:** the token endpoint is asked and the manifest arrives, exit 0, for both header forms.

### EXT-252 [Low] (NOT FIXED): S3 uploads above 78.1 GiB cannot succeed and are not refused up front

- **Severity / confidence:** Low. The fixed part size is Confirmed on Linux; the failure at part 10,001 was not re-run.
- **Repro:** `truncate -s 83886080001 big; curl -v -T big s3://b/k`
- **Expected:** a part size that fits the known length, as Azure uploads use (ADR-1213), or a refusal before sending.
- **Actual:** parts of 8,388,608 bytes, which need 10,001 parts against S3's limit of 10,000.
- **Likely source:** `S3Operations.UploadAsync`, fixed `partSize`.
- **Acceptance:** the first part is large enough for at most 10,000 parts, or curl exits before the first part.

### EXT-253 [Low] (NOT FIXED): `--max-filesize` is ignored by s3, gs, az, abfs and oci

- **Severity / confidence:** Low, Confirmed.
- **Repro:** `curl --max-filesize 2 s3://b/k -o o` on an 8-byte object. The same on gs, az, abfss and oci.
- **Expected:** exit 63, as smb gives, or a refusal with exit 4.
- **Actual:** exit 0, whole object written.
- **Likely source:** the storage handlers never read `MaxFileSize`.
- **Acceptance:** exit 63 on all of them.

### EXT-258 [Low] (NOT FIXED): `oci://` fails when a registry redirects to itself

- **Severity / confidence:** Low, Confirmed (TLS mock, Windows).
- **Repro:** a blob GET is answered 307 to `/store/x` on the same registry, which also needs the token; `curl -k -u u:p oci://127.0.0.1:P/one@sha256:<digest>`.
- **Expected:** the token is kept on the same origin, or the second 401 is answered.
- **Actual:** the redirected request has no `Authorization`; exit 67.
- **Likely source:** `OciPullFlow.FollowRedirectsAsync` always passes a null authorization.
- **Acceptance:** exit 0 with the blob, and still no token sent to another host.

### EXT-260 [Low] (NOT FIXED): `--resumable-upload` reporting and fallback errors

- **Severity / confidence:** Low, Confirmed. **Platforms:** Windows, Linux (307 on Windows only).
- **Repro:** a. creation answered 413 or 307. b. the server closes the OPTIONS connection without answering. Both: `curl -sS --resumable-upload -T f20k URL -w '%{http_code} %{size_upload}\n'`
- **Expected:** a. size 0. b. a plain upload; ADR-1658: "An OPTIONS that fails ... counts as no support".
- **Actual:** a. `413 20000` and `307 20000`. b. `curl: (52) Empty reply from server`.
- **Source:** `ResumableUploadOutcome`, `ResumableUploadTransferHook`.
- **Acceptance:** a prints 0; b stores the file.

## Acceptance criteria

- [x] Every finding above was run on each platform it names, and Notes gives its result.
- [x] Every one that still reproduces, wholly or partly, has its own task with what was measured; the others are named as fixed with their task.

## Notes

Measured 2026-12-23 by session lane 7: build of `work/dark-factory` at `f903cf379a`. Windows: `dotnet run --no-build --project Hosts/Curl/Curl.Console -- <options>`. Linux: a self-contained linux-x64 `dotnet publish` (not AOT) run in WSL Ubuntu. Servers: a C# stand-in on loopback (HTTP and self-signed HTTPS; tus, IETF upload draft, cache, OCI registry and token, S3, Cloud Storage, Azure), and for EXT-244 `sigoden/dufs:v0.47.0` in my own container. `P` and `T` are its HTTP and HTTPS ports. All 10 pass; no task filed.

- EXT-240 (Windows, Linux): fixed (BL-7022). `-sS --resumable-upload -T f20k http://127.0.0.1:P/{tus240,ietf240}/files -w "%{http_code} %{size_upload}\n"`, first PATCH stores 10000: a second PATCH from offset 10000, 20000 stored, `204 20000`, exit 0; tus and IETF.
- EXT-241 (Windows, Linux): fixed (BL-7023). `-T f3k` with `Upload-Limit: max-append-size=1000`: three 1000-byte PATCHes, 3000 stored, exit 0.
- EXT-242 (Windows, Linux): fixed (BL-7024). `-s --cache-dir c URL`, then on a cached 404 `-sS -f` exit 22 and `--fail-with-body` exit 22 with the body; `--max-filesize 3` on a cached 5-byte 200 exit 63; `-f --retry 2` on a cached 503 reaches the server on all 3 attempts, exit 22.
- EXT-243 (Windows, Linux): fixed (BL-7025). gzip resource with `max-age=600`: plain then `--compressed` with one `--cache-dir` gives the decoded body, equal to an uncached `--compressed` download; in the reverse order the plain request gets the gzip bytes the server sends. Both second requests reach the server.
- EXT-244 (Windows): fixed (BL-7026). `-sS --webdav-sync sy http://127.0.0.1:47731/dir/` twice (`A.txt`, `a.txt`) and `/dirs/` twice (`D/f`, `d/f`): exit 23 each time, `--webdav-sync: <first> and <second> differ only by case and would be one local file`, naming both; nothing is downloaded.
- EXT-245 (Windows): fixed (BL-7027). `-sS -k -u u:p oci://127.0.0.1:T/two:latest` (two `WWW-Authenticate` lines) and `/comb:latest` (one combined line): token requested, manifest written, exit 0.
- EXT-252 (Linux): fixed (BL-7059). `truncate -s 83886080001 big; curl -v -T big s3://b/k`: part 1 has `Content-Length: 8388609`, so at most 10,000 parts. I stopped it after 40 s; the whole upload was not run.
- EXT-253 (Windows, Linux): fixed (BL-7059). `-sS --max-filesize 2 ... -o o` on an 8-byte object over `s3://`, `gs://`, `az://`, `abfss://`, an `oci://` blob by digest and an `oci://` tag: exit 63, `o` not written; each succeeds without the option. `abfs://` (plain HTTP on port 80) was not run.
- EXT-258 (Windows): fixed (BL-7036). `-sS -k -u u:p oci://127.0.0.1:T/one@sha256:<digest>` with a 307 to `/store/x`: the second request carries `Authorization`, blob written, exit 0. A 307 to `https://localhost:T` gets no `Authorization`, exit 0.
- EXT-260 (Windows, Linux): fixed (BL-7038). Creation answered 413 prints `413 0` and 307 prints `307 0`, exit 22 (307 was run on both); OPTIONS closed without an answer: one plain PUT stores 20000 bytes, `201 20000`, exit 0.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: cb9eb4b3 70d3b3cb.
- 2026-12-23: Doing -> Done. Re-check finished: all 10 findings pass. No code changed, so no CI run is needed.
