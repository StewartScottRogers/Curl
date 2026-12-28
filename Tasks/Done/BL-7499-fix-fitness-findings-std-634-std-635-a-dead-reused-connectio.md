---
id: BL-7499
title: Fix fitness findings STD-634, STD-635: a dead reused connection is not retried, or ends with the wrong exit code
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Transfer/Core/Curl.Core.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7499 — Fix fitness findings STD-634, STD-635: a dead reused connection is not retried, or ends with the wrong exit code

## Goal

STD-634, STD-635 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-634 [Low] (new): A reused connection that dies after part of the status line is not retried

- Confidence: Confirmed (twice, Windows)
- Protocol/area: HTTP/1.x connection reuse
- Repro: mock on port P: keep-alive server; answers the first request on each connection with `HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok`; on the second request on the same connection it sends only the bytes `HTTP/1.1 2` and closes. Then `curl -sS -m 5 http://127.0.0.1:P/a http://127.0.0.1:P/b -w '[%{http_code} %{num_connects} %{exitcode}]'`. The same happens with `--next` followed by -d, -T, -F or -I.
- Expected (curl 8.24.0): no complete header line arrived, so the request is retried on a new connection: `ok[200 1 0]ok[200 1 0]`, exit 0, no stderr.
- Actual: `ok[200 1 0][000 0 52]`, `curl: (52) Empty reply from server`, exit 52. (A server that sends nothing, or resets, before closing is retried by both, and so is nothing different after a complete header line.)
- Likely location: the dead-reused-connection retry test in the HTTP/1 handler; it should count bytes of complete header lines, not any byte received.
- Acceptance check: the repro prints `ok[200 1 0]ok[200 1 0]`, exit 0.

### STD-635 [Low] (new): `-T .` (and on Linux `-T -` from a pipe) on a dead reused connection reports 52/56 instead of 65

- Confidence: Confirmed (Windows -T ., Linux -T - from a pipe)
- Protocol/area: HTTP/1.x upload, connection reuse
- Repro: same keep-alive mock, but on the second request of a connection it reads the request and closes without answering (or resets). Linux: `echo -n hi | curl -sS -m 5 -o /dev/null http://127.0.0.1:P/a --next -sS -T - -w '[%{exitcode}]' http://127.0.0.1:P/b`. Windows: `curl -sS -m 5 http://127.0.0.1:P/a --next -sS -T . http://127.0.0.1:P/b < f`.
- Expected (curl 8.24.0): `curl: (65) seek callback returned error 2`, exit 65 (the retry cannot rewind stdin).
- Actual: `curl: (52) Empty reply from server`, exit 52 (with a reset: `curl: (56) Recv failure: Connection was reset`, exit 56).
- Likely location: Curl.Core rewind-on-retry path (IRewindableUpload) for the dead-connection retry.
- Acceptance check: the repro exits 65 with the seek message.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-634's acceptance check holds on the platforms it names.
- [x] STD-635's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Measured with curl 8.24.0 (official Windows build, and `i81b4u/byo-curl` on Linux) against a loopback keep-alive server.

- STD-634: a reused connection that closes or resets before the first line of the response is whole is retried once on a new one, with every request kind tried (`-d`, `-F`, `-I`, `-T`, `-L`, `-Z`). After a whole status line, or a whole `100 Continue`, it is not.
- STD-635: an upload that was read and cannot be sent again ends that retry with exit 65, and `%{conn_id}` stays the dead connection's.
- Not copied: on Windows curl takes a pipe under `-T -` as rewound and sends only what is left of it, exit 0. Curl exits 65 there too (`Documentation/Known-Upstream-Curl-Defects.md`).
- Left: when a slow pipe gives a second piece after the connection died, curl's write fails first and it exits 55 (`Send failure`) without a retry; Curl notices the end while it waits and exits 65.

Commit b1d32ffe10; the whole CI run passed before the last rebase (run 52248704094).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 8b8dbd73 84a26bc5 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52255259873 passed
