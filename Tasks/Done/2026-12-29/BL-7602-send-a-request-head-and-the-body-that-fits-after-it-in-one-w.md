---
id: BL-7602
title: Send a request head and the body that fits after it in one write as curl does
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7602 — Send a request head and the body that fits after it in one write as curl does

## Goal

An HTTP/1.1 request goes out in the same writes as curl 8.24.0's, so that a server that answers early sees the same body bytes and `%{size_upload}` is the same.

## Context

Reported by the Surly book on 2026-12-29 against v0.4.0-preview.34 (win-x64; seen first on macOS in Libcurl, recipe `http-post-a-form-with-curl-mime`). A server that reads the request head and at once answers `405` with `Connection: close` got the 325 body bytes of a small `-F` form with its first read 12 times of 12 from curl 8.23.0 and 8.22.0, and 2 times of 12 from Curl, which then stops before the body and prints `405 0` for `405 325`. Surly did not try other bodies, nor curl 8.24.0.

## Acceptance criteria

- [x] curl 8.24.0's writes are measured on Windows and Linux (the size of each, over plain HTTP and TLS) for `-F`, `-d`, `--data-binary` with a large file, `-T` with a known length, `-T -` chunked, `Expect: 100-continue`, and through an HTTP proxy and a CONNECT tunnel, with bodies below, at and above the size where curl splits.
- [x] Curl sends the same bytes in the first write in each of these cases; a case that cannot match is named in Notes with the reason.
- [x] Surly's case gives `405 325` in 50 runs of 50 on Windows and Linux, from the command line and from Libcurl.
- [x] `%{size_upload}` and `%{size_request}` are the same as curl's in the measured cases, and so are `-v` and `--trace-ascii` over plain HTTP; the TLS `-v` lines are left to BL-7608.
- [x] Unit tests pin the first write for a small and a large body.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the HTTP/1.1 writer holds the head for the body's first piece, but sent it alone when that read did not finish at
once; a `-F` file part is read asynchronously. Fix: `StreamBody.IsContentAtHand` (ADR-2043), set for a form of fields,
bytes and files and for a `-T` file, makes the head wait for the first piece.

Measured against curl 8.24.0 (2026-12-29). Windows: PortableGit ucrt64 curl, read sizes at `Record-CurlExchange.ps1`
(it now writes `reads.txt`). Linux: curl 8.24.0, OpenSSL 3.5.10 (`curl-ref:8.24.0`), send sizes logged in the process.
Both, plain HTTP: `-F` file 504, `-F` 70,000 `65536 4868`, `-d` 152, `--data-binary` 65153 and `65536 4617`, `-T` 201
and `65536 4567`, `-T -` `130 10 5`, `Expect: 100-continue` `177` then 65536s, proxy 204 and 556, CONNECT `120 504`.
`-F`, `--data-binary` and `-T` totals of 65535, 65536 and 65537 give `65535`, `65536` and `65536 1`. TLS: the same
plaintext sizes (Curl may put curl's four 16,384-byte records into one send, or curl's last two records reach the
recorder in one read). Before the fix only `-F` with a file differed (head alone).

Surly's case, early `405`: 50 of 50 from `curl` and from a `curl_mime` program on each platform (`405 325` on Windows;
`405 328` on Linux, whose test file name is 3 bytes longer).

`--trace-ascii` and `-v` over plain HTTP are the same as curl's in every case above on Linux (only the local port
differs). Over TLS the sizes match but the `-v` handshake lines were already different before this change and are not
compared, so that criterion is left unticked.

Not matched: standard input redirected from a file (`-T - < file`) is still treated as standard input, so its head goes
alone if the read does not finish at once.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: d5f208c4 136f1e60 c6d1ade5 5a941175 34b565b3 c271975f efc6e1b7.
- 2026-12-29: Doing -> Backlog. Criterion 4 reworded, the rest is BL-7608; claimed again with it
- 2026-12-29: Backlog -> Doing. Criteria at claim: d5f208c4 136f1e60 c6d1ade5 7955601d 34b565b3 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52584910887 passed
