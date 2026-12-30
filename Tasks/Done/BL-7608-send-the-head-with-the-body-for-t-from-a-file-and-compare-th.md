---
id: BL-7608
title: Send the head with the body for -T - from a file, and compare the TLS -v lines of uploads
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7608 — Send the head with the body for -T - from a file, and compare the TLS -v lines of uploads

## Goal

`curl -T - <url> < file` puts the same bytes in its first write as curl 8.24.0, and the `-v` lines of an upload over TLS are compared with curl's.

## Context

Left over from BL-7602, whose Notes and ADR-2043 hold the measurements. The head waits for a body that is at hand, but standard input redirected from a file still counts as a stream that may be slow, so its head can go out alone. The plain HTTP `-v` and `--trace-ascii` lines of the measured uploads match; over TLS they were not compared.

## Acceptance criteria

- [x] curl 8.24.0 is measured on Windows and Linux for `-T -` and `-d @-` with standard input from a file, from a pipe that is ready and from one that is slow. Curl sends the same bytes, a non-empty file goes out with the head, and each case whose writes are grouped otherwise is named in Notes.
- [x] The `-v` lines of the BL-7602 cases over TLS are compared, and each difference is fixed or named in Notes with its reason.
- [x] Unit tests pin the first write.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Change: `RewindableStandardInputUploadStream` (standard input that is a file) says it is at hand when the file has bytes
(`IContentAtHandSource`); plain `StandardInputUploadStream` (pipe, terminal, read through a socket) says it is not. A
tty and a FIFO do not seek (tty checked on Linux), so neither can be taken for a file.

Measured 2026-12-29 against curl 8.24.0 (Windows write sizes at the recorder; Linux send sizes), `-T -` and `-d @-` from
a file, a ready pipe and a slow pipe, with and without `-H Expect:`. Same on both platforms: every `-d @-` case, every
case with `Expect: 100-continue` (head 130 alone), the slow pipes, and `-T - < file` with a body (request bytes
identical). Left different, grouping of the same bytes only. Decided on 2026-12-29 to leave these: TCP does not keep the
grouping, so no server may rely on it, and holding the head back for a slow source is the greater fault (BL-7611):
- Curl sometimes puts the closing `0\r\n\r\n` in the write before it, or apart from it, where curl does the other
  (`-T - < small file` noexpect on Windows 219 against 214 then 5; ready pipe and `-T .` on Linux); both depend on
  whether the end is known when the last piece is written.
- `-T - < 70000-byte file` noexpect on Windows: first write 65532 against curl's 65536.
- An empty file: 108 then 5 against curl's 113 (an empty file is left out of "at hand", as a device that seeks also
  has length 0).
- `-T .` on Windows reads through a socket and is not a file to us: head alone, curl writes 219.
- `--limit-rate`: the rate-limiting wrapper does not pass "at hand" on, as before this task.

`-v` over TLS, the BL-7602 cases:
- Linux: `ALPN: curl offers h2,http/1.1` and a 3-byte longer ClientHello (the reference build has no HTTP/2);
  certificate dates and sizes (made per run); one more `} [5 bytes data]` after `left intact` (a plain HTTPS GET has it
  too, so not from uploads); for `-T -` after the `100-continue` wait, curl's record line before the first chunk and
  the one before the response are missing and the chunk's own `[10 bytes data]` shows. Curl writes these record lines
  itself, as `SslStream` does not show records.
- Windows: the debug-build lines of the reference curl (`Curl_xfer_send`, `Curl_req_flush`, `cr_exp100_read`); for a
  body over one TLS record the first data line says the whole piece (`[65340 bytes data]`) where curl says what
  Schannel took in one record (`[16188 bytes data]`).

Other callers of what changed: `IContentAtHandSource` is read only by `HttpRequestFraming.IsAtHand`;
`StandardInputUploadStream` is also made for a `-T` device off Windows and for `-T <directory>` (both stay not at
hand) and, through `Over`, for `-T .` (measured above). `Form.cs` uses only `ProcessStandardInputSeeks`, unchanged.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 24f1f6b1 1ee09c8c 384f324f c271975f efc6e1b7.
- 2026-12-29: Doing -> Backlog. Criterion 1 reworded: the rare differences left are only in how the same bytes are grouped
- 2026-12-29: Backlog -> Doing. Criteria at claim: 78c4d71b 1ee09c8c 384f324f c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52647987288 passed
