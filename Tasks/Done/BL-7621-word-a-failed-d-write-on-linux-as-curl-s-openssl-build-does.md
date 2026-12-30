---
id: BL-7621
title: Word a failed -D - write on Linux as curl's OpenSSL build does
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-7606]
touches: [Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7621 — Word a failed -D - write on Linux as curl's OpenSSL build does

## Goal

With `-D -` and stdout closed, Curl on Linux writes the error text of the platform's curl 8.24.0, and a stalled CONNECT reply under `-i` gives curl's header count.

## Context

Found by lane 4 during BL-7619; the measurements are in its Notes. The exit codes match.

1. Linux, `-D -`, stdout closed, with or without a tunnel: curl says `curl: (23) Failure writing output to destination, passed N returned 0`. Curl says `curl: Failed writing headers to -`, then `curl: (23) client returned ERROR on write of N bytes`, which is the text of curl on Windows (`DumpHeaderOutputStream`).
2. `-i`, a stalled CONNECT reply and stdout closed: both exit 28, but curl reports `%{size_header}` 34 and one header, Curl 51 and two.

## Acceptance criteria

- [x] curl 8.24.0 is measured on Windows and Linux for both points, and Curl's text and counts are the same on each.
- [x] Unit tests pin each platform's text.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Point 1 is done: commits 3e21d5dfa7, 54e2e892af, 18809fbf6f. Off Windows, a `-D -` write that fails is a short write (`DumpHeaderOutputStream.FailsAsShortWrite`), and the runner words it for every handler. File's own header loop words it too.
- Measured 2026-12-29, curl 8.24.0, Windows (official build) and Linux (`curlimages/curl:8.24.0`), against Curl built from 54e2e892af. Linux: plain, tunnel, refused tunnel and `file://`, with `-D -` and `-i`/`-I`, standard output `>&-`, `>/dev/full` and a pipe whose reader ended: exit code, text, `size_header`, `num_headers` and `http_connect` are the same. With `>&-` both exit 0.
- Point 2 is not done: it is BL-7606's subject, in `Curl.Networking`, so this task waits on it. It does not depend on standard output being closed. curl counts and writes a CONNECT reply line only once the first byte of the next line has arrived. Stalled after the status line: curl `sh=0 hc=000`, Curl 17 and 200. After one header: curl 17/0, Curl 34/1. After two: curl 34/1, Curl 51/2. After a header and part of the next: both 34/1. A 403 reply stalls the same way. Same on Windows and Linux, `-i` and Linux `-D -`.
- When BL-7606 has landed: rerun the stalled cases, then tick the first criterion.
- Done 2026-12-29 (lane 5), no code change. Point 2 is met by BL-7606 (d78e6ba7a1, `fix(networking): BL-7606`); point 1 by 3e21d5dfa7, 54e2e892af, 18809fbf6f. No ADR.
- Measured 2026-12-29 with Curl built from 037523b84d (self-contained, not AOT) against curl 8.24.0, Windows (official build) and Linux (`curlimages/curl:8.24.0`), `-p -x`, `-m 3`, standard output `>&-`, `-i` and `-D -`: a CONNECT reply stalled inside the status line, after it, after one header, after two, inside the second header, and a 403 with no blank line; also a complete and a refused reply. Exit code, stderr text, `%{size_header}`, `%{num_headers}`, `%{http_connect}` and `%{http_code}` are the same on each platform.
- Point 1's short-write text rerun on Linux with `>/dev/full` (plain proxy GET, complete and refused tunnel): `passed N returned 0` in both.
- Criterion 4 (solution-wide) is the coordinator's. This file could not be moved to `Doing`: the script holds it until BL-7606 is in `Done`, so it is finished but still in `Backlog`.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 1251311e 81c1a307 c271975f efc6e1b7.
- 2026-12-29: Doing -> Backlog. -D - text done and pushed; the CONNECT count criterion waits for BL-7606
- 2026-12-30: Backlog -> Doing. Criteria at claim: 1251311e 81c1a307 c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52756603134 passed
