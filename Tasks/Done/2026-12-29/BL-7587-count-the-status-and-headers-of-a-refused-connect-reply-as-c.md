---
id: BL-7587
title: Count the status and headers of a refused CONNECT reply as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-7588]
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests, Transfer/Engine/Curl.Engine.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-29
---
# BL-7587 — Count the status and headers of a refused CONNECT reply as curl does

## Goal

After a proxy's CONNECT or CONNECT-UDP reply fails, `%{http_connect}`, `%{size_header}` and `%{num_headers}` hold what curl gives.

## Context

Older differences measured in BL-7581 against curl 8.24.0 (its Notes have the details):

1. `Content-Length: x` in a refused reply: curl keeps the status and the count, Curl gives 000 and 0. Do BL-7588 first: until then, keeping the status would turn exit 8 into 22 with `-f`.
2. `%{num_headers}`: curl gives 0 with `--suppress-connect-headers`, counts the lines for `ftp` and `imap` (found in BL-7588), and counts a refused first line that holds a colon. Curl does none of the three.
3. CONNECT-UDP (`--http3-only` through a proxy): Curl leaves all three at 0 for a failed reply, and accepts a header line without a colon that curl refuses with exit 43.

## Acceptance criteria

- [x] Each of the three points gives curl 8.24.0's values and exit code, measured with the same replies as BL-7581.
- [x] Unit tests in the changed libraries pin each one.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed by session lane 3 on 2026-12-29 in ba86421b42, decided in ADR-2037 (it supersedes part of ADR-1434).

- Measured with curl 8.24.0 on Windows (official build) and Linux (`i81b4u/byo-curl:8.24.0-2026121601`): BL-7581's and BL-7588's replies again, and new ones over 15 schemes, over CONNECT-UDP with `--http3-only`, and for a refusal of an FTP data connection. `%{http_connect}`, `%{size_header}` and `%{num_headers}` are curl's for all of them on both platforms, but for the FTP data connection below.
- Point 1: the reader dropped the status with `Content-Length: x`; it keeps it now.
- Point 2: BL-7510's 0 for `ftp`, `imap`, `pop3` and `smtp` is right only once the server has sent a line through the tunnel, and for `gopher` once the tunnel is open. That case still gives 0. A refused, broken or silent tunnel now counts the reply's lines, a first line with a colon counts, a folded line does not, and `--suppress-connect-headers` counts none.
- Point 3: `MultiplexedConnectResult` carries the CONNECT-UDP reply; a line without a colon ends with exit 43, and `-f` gives exit 22.
- Also right now, from the same cause: a CONNECT or CONNECT-UDP reply that a time limit cuts short keeps, writes and counts the lines that had ended; an `http` transfer timed out in its open tunnel counts the reply's lines, and a `ws` one stops counting them at the server's own status line.
- `Abstractions` and `Http` are outside the task's first `touches` and were added.
- GitHub's whole CI run 52519285090 passed, quality gates included.

Differences left, all older than this task and not among its three points:

- FTP data connection refused by the proxy: `%{http_code}` is 227, curl 000; `%{num_headers}` is 4 for 3 (a control reply line with a colon), 2 for 4 (`Content-Length: x`), 1 for 3 (a broken reply), and 1 for 0 after a success with such a line.
- CONNECT-UDP: `%{num_connects}` is 0 for 1 when no status line came; a tunnel closed as soon as it opened gives exit 55 on Windows and 56 on Linux, curl 56 and 28; a silent one with `--connect-timeout` gives 55 for 28; a silent proxy with `--connect-timeout` says `Connection timeout`, curl `Proxy CONNECT aborted due to timeout`. CONNECT-UDP to an HTTP/2 proxy was not measured.
- Windows, `gopher` through a tunnel the server closes: exit 0 or 56 for curl's 56 or 55; the counts are equal.

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: e34b9a5f fdb7d842 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52521912581 passed
