---
id: BL-6849
title: Close GF-0150: A response header line that starts with a carriage return is reported as NUL byte in header, not Invalid header termination
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6849 — Close GF-0150: A response header line that starts with a carriage return is reported as NUL byte in header, not Invalid header termination

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0150 (A response header line that starts with a carriage return is reported as NUL byte in header, not Invalid header termination), so a later gap analysis measures each of `behaviour:test2111` as `match`.

## Context

- Finding: GF-0150, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test2111`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test2111 (a header line of CR, 'X-Bad: he', a NUL byte and 'llo'): expected 'reference curl exits 8; stdout 72 bytes: HTTP/1.1 200 OK\x0D\x0AContent-Length: 5\x0D\x0A...', actual 'stderr differs' (evidence 'was match; in-process and out-of-process differ'). Exit code and stdout agree. The reference says 'curl: (8) Invalid header termination', Curl 'curl: (8) NUL byte in header'. Probed by hand, the same line without the NUL byte draws 'Invalid header termination' from the reference and 'Carriage return found in header' from Curl, while a NUL byte inside an ordinary header line draws 'NUL byte in header' from both. Recorded in C:/curl-crosscheck/recorded/2111. Reproduce, once per binary: .\Record-CurlExchange.ps1 -Port 18991 -Response 'HTTP/1.1 200 OK\r\n\rX-Bad: hello\r\n\r\n' -CurlArgs '-sS','http://127.0.0.1:18991/' -OutDirectory "$env:TEMP\r2111" -Curl <curl.exe>

Suggestion, copied from the finding:

In Curl.Original.Protocol.Http.UnitLibrary, refuse a header line after the status line that starts with a carriage return and is not exactly CR LF: exit 8, 'Invalid header termination', checked before the NUL byte and carriage return checks. curl 8.24.0's http_rw_hd in lib/http.c takes any line starting with CR or LF as the end of the head and then requires it to be a bare LF or CR LF. The check belongs in HttpResponseHeadReader before its RefuseCarriageReturn call, with the text added to HttpTransferMessages.

## Acceptance criteria

- [x] `behaviour:test2111`: Curl answers what curl 8.24.0 answers, `reference curl exits 8; stdout 72 bytes: HTTP/1.1 200 OK\x0D\x0AContent-Length: 5\x0D\x0AHTTP/1.1 200 OK\x0D\x0AContent-Length: 5\x0D\x0A`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

A head line after the status line that starts with CR and is not exactly CR LF now fails exit 8, Invalid header termination, before the NUL and CR checks (HttpLine.SplitHeaderLine, lib/http.c http_rw_hd 8.24.0). Unit test Gf0150Tests; test2111 already in the ratchet. No option changed, so --ai-help is unaffected.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 4ddef85f 1fd5de8c 28346828.
- 2026-12-16: Doing -> Done. A head line starting with CR and not exactly CR LF fails exit 8, Invalid header termination, as curl 8.24.0
