---
id: BL-7518
title: Open a new connection for a second Digest challenge as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7518 — Open a new connection for a second Digest challenge as curl does

## Goal

A Digest answer that the server refuses with a new challenge ends as it does in curl 8.24.0.

## Context

Found by session lane 3 on 2026-12-27. When the server refuses a Digest answer and closes, and the new connection is challenged again, curl 8.24.0 writes `Digest authentication problem, ignoring.` and `%{num_connects}` is 2. Curl answers the second challenge, and `%{num_connects}` is 1. Record the exact server exchange in Notes before changing anything: a challenge with `stale=true` must still be answered.

## Acceptance criteria

- [x] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed by session lane 3 on 2026-12-28 in 615a7ebe1a; ADR-2024, and ADR-0692 and ADR-0699 are amended.

The exchange behind the report needs `--retry`: `401` with nonce n1, the connection dies at the answer, the resend with `nc=00000002` dies too, and the `--retry` attempt gets a `401` with nonce n2. curl 8.24.0 retries on the same handle, which keeps the nonce and the picked scheme: the attempt sends `Authorization` with its first request, writes `Digest authentication problem, ignoring.` for n2 and ends with the 401 (exit 0). Curl started each attempt afresh and got 200. Now `KeptHttpAuthentication` passes the state on. A challenge with `stale=true` is still answered. A second URL starts afresh in both programs.

Found by the comparison and fixed too:

- When the request that answers a challenge gets no response, `%{http_code}`, `%{http_version}`, `%{content_type}` and `%{num_headers}` are the challenge's.
- A 401 to a Basic answer that offers only Digest, or the reverse, is answered with the other scheme (`--anyauth`): within a transfer, after a redirect and in a `--retry` attempt. Curl ended with the 401.

60 exchanges give the same output in both programs on Windows and Linux, but for the bytes sent when `-m` ends an upload. Not built: the last rule for a proxy's 407.

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
- 2026-12-28: Doing -> Done. CI run 52302227845 passed
