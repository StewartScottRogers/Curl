---
id: GF-0150
title: A response header line that starts with a carriage return is reported as NUL byte in header, not Invalid header termination
area: behaviour
platform: windows
key: behaviour:header-line-starting-with-carriage-return-message
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test2111]
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests]
task: BL-6849
tasks: [BL-6849]
---
# GF-0150 - A response header line that starts with a carriage return is reported as NUL byte in header, not Invalid header termination

## Summary

Curl differs from upstream curl in behaviour: A response header line that starts with a carriage return is reported as NUL byte in header, not Invalid header termination.

## Evidence

test2111 (a header line of CR, 'X-Bad: he', a NUL byte and 'llo'): expected 'reference curl exits 8; stdout 72 bytes: HTTP/1.1 200 OK\x0D\x0AContent-Length: 5\x0D\x0A...', actual 'stderr differs' (evidence 'was match; in-process and out-of-process differ'). Exit code and stdout agree. The reference says 'curl: (8) Invalid header termination', Curl 'curl: (8) NUL byte in header'. Probed by hand, the same line without the NUL byte draws 'Invalid header termination' from the reference and 'Carriage return found in header' from Curl, while a NUL byte inside an ordinary header line draws 'NUL byte in header' from both. Recorded in C:/curl-crosscheck/recorded/2111. Reproduce, once per binary: .\Record-CurlExchange.ps1 -Port 18991 -Response 'HTTP/1.1 200 OK\r\n\rX-Bad: hello\r\n\r\n' -CurlArgs '-sS','http://127.0.0.1:18991/' -OutDirectory "$env:TEMP\r2111" -Curl <curl.exe>

## Suggestion

In Curl.Original.Protocol.Http.UnitLibrary, refuse a header line after the status line that starts with a carriage return and is not exactly CR LF: exit 8, 'Invalid header termination', checked before the NUL byte and carriage return checks. curl 8.24.0's http_rw_hd in lib/http.c takes any line starting with CR or LF as the end of the head and then requires it to be a bare LF or CR LF. The check belongs in HttpResponseHeadReader before its RefuseCarriageReturn call, with the text added to HttpTransferMessages.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6849.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
