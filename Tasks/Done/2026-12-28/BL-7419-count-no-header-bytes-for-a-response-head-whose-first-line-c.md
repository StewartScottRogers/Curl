---
id: BL-7419
title: Count no header bytes for a response head whose first line could not be written
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Exchange.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.HeaderWriting.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.HeadExchange.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.TransferFailures.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHead.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadBuilder.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferException.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerHeaderWriteFailureTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/TransferReport.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/TransferReportHeaderCountTests.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-28
---
# BL-7419 — Count no header bytes for a response head whose first line could not be written

## Goal

`%{size_header}` and `%{num_headers}` are 0, as with curl 8.24.0, when the output fails on the first line of a response head.

## Context

Measured by session lane 3 on 2026-12-26 on Windows with `-sS -i -o <a path whose folder is missing> -w "%{http_code} %{size_header} %{num_headers} %{exitcode}"` against a server that sends a `103` with one header and then a `200`:
curl gives `103 0 0 23`, Curl gives `103 40 1 23`. curl counts each header line once it is written, Curl the whole head. `-v` differs for the same reason: curl shows only `< HTTP/1.1 103 Early Hints` before the failure, Curl the whole head.

## Acceptance criteria

- [x] The case above, the same with a `200` alone, and an output that fails on a later line are measured with curl 8.24.0, and Curl gives the same `-w` values and `-v` lines.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Done in 4526a2a953, session lane 6, 2026-12-28, and its `-i` part in 334be5a67d (BL-7533).
- Cause: a head was counted whole before it was written, and a 1xx head was shown whole before it was written. Each line is now shown, then written, then counted. `%{num_headers}`, `%{header_json}`, `%{content_type}` and `%{redirect_url}` follow the same rule.
- Measured with curl 8.24.0 on Windows and Linux and now equal: `-i -o` and `-D` into a missing folder on a 103 (`103 0 0 23`) and on a 200 (`200 0 0 23`), and `-D` to a full disk that fails on a later line, over 1xx heads, redirects and folded headers.
- `-i` or `-I` to an output that opens and then fails, such as a full disk: curl ignores the failed header write there, so it shows and counts the whole head and fails only at the body or at the close. That is a rule of the output, not of the head, and was done and measured in BL-7533.
- Two differences of wording remain with `-D` to a full disk: a line longer than the output buffer is `Failure writing output to destination, passed N returned M` in curl, where M depends on the C library; and when the empty line fails, curl shows it before `Failed writing headers to out`, Curl after.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52273091222), before the last rebase; the build and the tests of the changed areas passed on Windows after it.

## Log

- 2026-12-26: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: c307bc65 40307d67 c271975f.
- 2026-12-28: Doing -> Done. CI run 52313853732 passed
