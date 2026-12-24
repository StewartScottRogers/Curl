---
id: BL-7174
title: Fix fitness finding STD-610: A `Transfer-Encoding: chunked` header without a body drops `-C` and doubles Digest requests
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.FitnessStd610.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7174 — Fix fitness finding STD-610: A `Transfer-Encoding: chunked` header without a body drops `-C` and doubles Digest requests

## Goal

Finding STD-610 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-610 [Medium] (new): A `Transfer-Encoding: chunked` header without a body drops `-C` and doubles Digest requests

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** Medium (a corrupt file with exit 0, but the header is unusual on a download). **Confidence:** Confirmed. **Area:** `-H`, `-C`, `--digest`. **Platforms:** Windows, Linux.
- **Set-up:** a server that honours `Range` on `/file` (content `0123456789`), and any 200 answer on `/a`.
- **Repro 1:** `curl -sS -C 3 -H "Transfer-Encoding: chunked" U/file`
- **Expected 1:** request has `Range: bytes=3-`, output `3456789`.
- **Actual 1:** no `Range` header, output `0123456789`, exit 0. With `-o` this adds the whole file to the partial one. When the server ignores ranges, curl exits 33 and the port exits 0.
- **Repro 2:** `curl -sS --digest -u a:b -X PUT -H "Transfer-Encoding: chunked" U/a`
- **Expected 2:** one PUT.
- **Actual 2:** two PUTs, although the first was answered 200.
- **Likely source:** the `sendsBody` value passed to `HttpDownloadConditions` and the Digest probe treat the header as a body. Exact place not located.
- **Acceptance:** repro 1 prints `3456789`. In repro 2 the server logs one request.
- **Second check by the orchestrator:** repro 1 was run twice on Windows and twice on Linux: a 3-byte partial file became `0120123456789`; official curl 8.24.0 completes it correctly.

## Acceptance criteria

- [ ] STD-610's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced by 10 tests that failed on the unfixed library. Cause: the empty chunked body `-H "Transfer-Encoding: chunked"`
  adds counted as a request body. New `HttpRequestFraming.HasOwnBody` is used for `-C`/`-r`, the 416 rules, the Digest and
  NTLM probes and `--aws-sigv4`.
- Measured curl 8.24.0 (Windows, official build) with and without `-X PUT`: it treats all of these as a GET. The built
  Debug curl.exe then sent the same request bytes, output and exit code in every case but `--ntlm`, which that curl build
  does not support. No ADR: measured behaviour.

- Handoff 2026-12-23 (reboot): fix committed locally (`fix(http): BL-7174`) with BL-7253 filed; all 3425 HTTP tests,
  gates (0 failing) and build passed before the last rebase. Not yet retested after rebasing (only dpop files changed
  since the Http retest was queued, plus Http2/Http changes before it), so not pushed. Next: build and test
  `Curl.Original.Protocol.Http.UnitTests`, rebase, dedupe, push. Then a Linux (WSL) end-to-end check of `-C` with
  `-H "Transfer-Encoding: chunked"` before ticking the first criterion (`handoff/BL-7174-measure.ps1`; the linux-x64
  publish must not be piped through `Select-Object -First`, which stops it early).
- BL-7175 (next, not claimed): measured with curl 8.24.0 (`handoff/BL-7175-measure.ps1`): on a hidden file a failed
  `-D` truncation is ignored and headers are appended; `--etag-save` succeeds, replacing the content. Fix in
  `Curl.Console`: `-D` falls back to Append when Truncate fails; `SaveEtagToFileAsync` opens Append and SetLength(0).
  `-o`, `--stderr`, `--trace`, `--libcurl`, `-w %output{}` already match. BL-7171 looks already fixed by BL-7153.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: ad85c6c0 be179a8f 06ae493a c271975f efc6e1b7.
