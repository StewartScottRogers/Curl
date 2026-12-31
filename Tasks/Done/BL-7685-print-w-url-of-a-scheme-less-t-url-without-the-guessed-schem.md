---
id: BL-7685
title: Print -w url of a scheme-less -T URL without the guessed scheme as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7685 — Print -w url of a scheme-less -T URL without the guessed scheme as curl does

## Goal

-w %{url} of a -T transfer whose URL has no scheme and names no file prints the URL with the file name appended and no guessed scheme, as curl 8.24.0 does.

## Context

Found during BL-7684. Measured on Windows: `-s -w [%{url}][%{url_effective}] -T up.txt 127.0.0.1:1/` prints `[127.0.0.1:1/up.txt][http://127.0.0.1:1/up.txt]` with curl 8.24.0 and `[http://127.0.0.1:1/up.txt][http://127.0.0.1:1/up.txt]` with Curl. A --skip-existing transfer with `-T up.txt h/` prints `[h/up.txt]` with curl; Curl was read only there (UrlWithUploadFileName returns the URL with the guessed scheme). Start at UrlWithUploadFileName in CurlCommandRunner.WriteOut.cs.

## Acceptance criteria

- [x] A unit test shows %{url} of `-T up.txt 127.0.0.1:1/` is `127.0.0.1:1/up.txt`, and of the same transfer under --skip-existing likewise, as measured with curl 8.24.0.

## Notes

- Fixed in 46b3d58582. Cause: UrlWithUploadFileName returned the transfer URL, guessed scheme included; it now drops a scheme that was not typed (no ADR: it follows measured curl). Tests: Af0623UploadWriteOutUrlTests; Curl.Console.UnitTests 4468 passed, 0 failed; Curl.Console gate 0 failing members. Also changed beyond touches: that test file and Internals.md. Follow-ups: BL-7686, BL-7687.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 9f184e9d.
- 2026-12-30: Doing -> Done. CI run 52914159195 passed
