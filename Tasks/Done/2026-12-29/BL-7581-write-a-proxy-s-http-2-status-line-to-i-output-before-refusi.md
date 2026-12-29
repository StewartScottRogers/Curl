---
id: BL-7581
title: Write a proxy's HTTP/2 status line to -i output before refusing it
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests, Transfer/Engine/Curl.Engine.UnitLibrary, Transfer/Engine/Curl.Engine.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-29
---
# BL-7581 — Write a proxy's HTTP/2 status line to -i output before refusing it

## Goal

When a proxy answers CONNECT with an HTTP/2 or HTTP/3 status line, `-i` output and `%{size_header}` are the same as curl 8.24.0's.

## Context

Found by lane 3 during BL-7572 and older than that task. A proxy answers CONNECT with an `HTTP/2` or `HTTP/3` status line: curl 8.24.0 and Curl both exit 8, but with `-i` curl also writes that line to stdout and counts it in `%{size_header}`. Curl does neither.

## Acceptance criteria

- [x] Measured against curl 8.24.0 on Windows and Linux with `-i`, `-v`, `-D`, `--suppress-connect-headers` and `-w '%{size_header}'`: output, exit code and counts are the same.
- [x] A test with a fake connection pins the written line and the count.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed by session lane 3 on 2026-12-28 in d45e8b6375. No ADR: Curl now does what curl does.

- Cause: `HttpProxyTunnel` kept a refused first line only for `-v`, with an empty head, and `TcpConnector` counted no bytes for a reply without a status. The line is now the reply's head. `Curl.Engine` counts it for `ftp` and `ws` (`ConnectionEndPointRecorder`), which this task's `touches` did not name.
- Measured with curl 8.24.0 on Windows (official build) and Linux (`i81b4u/byo-curl:8.24.0-2026121601`): 21 replies, each with `-i`, `-v`, `-D`, `-i -D`, `-I`, `-f -i`, `--suppress-connect-headers` with `-i -v` and with `-D`, and over `https`, `ftp` and `ws`. For every CONNECT reply that starts with an `HTTP/2` or `HTTP/3` line, Curl's output, exit code, `%{http_connect}`, `%{size_header}` and `%{num_headers}` equal curl's on both platforms; the one exception is `-f` after a 407, below.
- Fixed with it, in the same code: an empty first line is exit 8, `Weird server reply` (was exit 7); a stray carriage return in the first line is `Carriage return found in header`; after a 407, `%{num_headers}` counts the refused reply; a refused CONNECT-UDP reply shows its first line under `-v`.
- GitHub's whole CI run 52463035880 passed, quality gates included.

Differences left, all older than this task:

- `-f` (wrong exit code): when the last CONNECT status is 400 or above but the reply itself fails, curl exits with the reply's own code (8, 43 or 56) and Curl with 22. Seen for a 403 cut short, or with a NUL, a stray CR or a line without a colon, and for a 407 followed by a refused or cut reply. Each protocol handler makes this test itself (`ProxyConnectResponseCode >= 400`).
- `Content-Length: x` in a refused CONNECT reply: curl keeps the status in `%{http_connect}` and the count in `%{num_headers}`; Curl gives 000 and 0. Keeping the status before `-f` is fixed would turn exit 8 into 22, so it was left. `%{size_header}` is now right.
- `%{num_headers}`: curl gives 0 with `--suppress-connect-headers` where Curl counts the lines, counts them for `ftp` where Curl gives 0, and counts a refused first line that holds a colon (`garbage: x`).
- CONNECT-UDP (`--http3-only` through a proxy): Curl leaves `%{http_connect}`, `%{size_header}` and `%{num_headers}` at 0 for every failed reply, and accepts a header line without a colon that curl refuses with exit 43.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: eeb6b55e dbe0e5c7 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52467433815 passed
