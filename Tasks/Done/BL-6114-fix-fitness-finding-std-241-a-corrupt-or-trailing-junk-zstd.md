---
id: BL-6114
title: Fix fitness finding STD-241: a corrupt or trailing-junk zstd body in a chunked response gives the generic error text
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs, Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.ChunkedDecoderFailure.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6114 — Fix fitness finding STD-241: a corrupt or trailing-junk zstd body in a chunked response gives the generic error text

## Goal

STD-241 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: a corrupt or trailing-junk zstd body in a chunked response gives the generic error text. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 2 variants) · **Area:** HTTP `--compressed` (zstd), both platforms.
- **Mock server:** `/enc?t=zstd&garbage=1&chunked=1` sends a zstd body with garbage after byte 10 using chunked transfer encoding; `trail=1` appends junk after the frame instead.
- **Repro:** `curl -sS --compressed -o o.txt "http://127.0.0.1:24785/enc?t=zstd&garbage=1&chunked=1"` (and `…t=zstd&trail=1&chunked=1`).
- **Expected (REF 8.22 and REF2):** `curl: (61) Failed reading the chunked-encoded stream`, exit 61; the first leaves no `o.txt`, the second 900 bytes.
- **Actual (.NET):** `curl: (61) Unrecognized or bad HTTP Content or Transfer-Encoding`; exit code and files match. Non-chunked zstd matches.
- **Likely location:** `Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs`, `WriteChunkDataAsync`, remaps only `ReceivedDataWriteFailed`; curl uses the chunked message for any decoder error that set no message of its own (zstd), while zlib keeps its own message.
- **Acceptance check:** the first repro prints `curl: (61) Failed reading the chunked-encoded stream`.

## Acceptance criteria

- [x] the first repro prints `curl: (61) Failed reading the chunked-encoded stream`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- The earlier run left nothing behind (clean tree, only the claim commit); this run did all the work.
- Measured with `Record-CurlExchange.ps1` against curl 8.22.0 Schannel (`C:\Program Files\Git\ucrt64\bin\curl.exe`),
  `-sS -v --compressed`, chunked: a zstd reserved block type (no body), a zstd frame then `junk`
  (body written) and corrupt Brotli (no body) each print `* Failed reading the chunked-encoded stream`
  and `curl: (61) Failed reading the chunked-encoded stream`; gzip then `XYZ` prints the same two
  lines with exit 23. Our binary gives the same for the first repro and writes no `-o` file.
- So `WriteChunkDataAsync` now remaps the generic exit 61 text as well as the exit 23 one, and
  reports the chunked message as a `-v` line for both (the exit 23 `-v` line was missing too).
- Choice: the remap keys on the message text. It also covers the rare gzip or deflate fault whose
  zlib text Curl cannot name (ADR-0031 gives it the generic text); curl would print zlib's own text
  there, which neither the old nor the new message matches. Naming those faults is outside this task.
- `touches` widened to the new test file and `HttpTransferMessages.cs` (its doc comment said exit 23
  only); no other task in Doing names either.
- `Measure-CodeQuality.ps1` for the HTTP library: 100% line and branch, 0 failing members.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: fa1d78ae 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. A corrupt or trailing-junk zstd or Brotli body in a chunked response now fails with the chunked-stream message, as curl 8.22.0 does
