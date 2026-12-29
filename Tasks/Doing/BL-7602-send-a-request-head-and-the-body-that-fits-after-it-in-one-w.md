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
completed:
---
# BL-7602 — Send a request head and the body that fits after it in one write as curl does

## Goal

An HTTP/1.1 request goes out in the same writes as curl 8.24.0's, so that a server that answers early sees the same body bytes and `%{size_upload}` is the same.

## Context

Reported by the Surly book on 2026-12-29 against v0.4.0-preview.34 (win-x64; seen first on macOS in Libcurl, recipe `http-post-a-form-with-curl-mime`). A server that reads the request head and at once answers `405` with `Connection: close` got the 325 body bytes of a small `-F` form with its first read 12 times of 12 from curl 8.23.0 and 8.22.0, and 2 times of 12 from Curl, which then stops before the body and prints `405 0` for `405 325`. Surly did not try other bodies, nor curl 8.24.0.

## Acceptance criteria

- [ ] curl 8.24.0's writes are measured on Windows and Linux (the size of each, over plain HTTP and TLS) for `-F`, `-d`, `--data-binary` with a large file, `-T` with a known length, `-T -` chunked, `Expect: 100-continue`, and through an HTTP proxy and a CONNECT tunnel, with bodies below, at and above the size where curl splits.
- [ ] Curl sends the same bytes in the first write in each of these cases; a case that cannot match is named in Notes with the reason.
- [ ] Surly's case gives `405 325` in 50 runs of 50 on Windows and Linux, from the command line and from Libcurl.
- [ ] `%{size_upload}`, `%{size_request}`, `-v` and `--trace` output are the same as curl's in the measured cases.
- [ ] Unit tests pin the first write for a small and a large body.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: d5f208c4 136f1e60 c6d1ade5 5a941175 34b565b3 c271975f efc6e1b7.
