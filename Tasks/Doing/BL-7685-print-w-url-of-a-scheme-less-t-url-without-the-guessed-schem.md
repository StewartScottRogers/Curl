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
completed:
---
# BL-7685 — Print -w url of a scheme-less -T URL without the guessed scheme as curl does

## Goal

-w %{url} of a -T transfer whose URL has no scheme and names no file prints the URL with the file name appended and no guessed scheme, as curl 8.24.0 does.

## Context

Found during BL-7684. Measured on Windows: `-s -w [%{url}][%{url_effective}] -T up.txt 127.0.0.1:1/` prints `[127.0.0.1:1/up.txt][http://127.0.0.1:1/up.txt]` with curl 8.24.0 and `[http://127.0.0.1:1/up.txt][http://127.0.0.1:1/up.txt]` with Curl. A --skip-existing transfer with `-T up.txt h/` prints `[h/up.txt]` with curl; Curl was read only there (UrlWithUploadFileName returns the URL with the guessed scheme). Start at UrlWithUploadFileName in CurlCommandRunner.WriteOut.cs.

## Acceptance criteria

- [ ] A unit test shows %{url} of `-T up.txt 127.0.0.1:1/` is `127.0.0.1:1/up.txt`, and of the same transfer under --skip-existing likewise, as measured with curl 8.24.0.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 9f184e9d.
