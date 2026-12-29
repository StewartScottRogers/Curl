---
id: BL-7614
title: Set FailedBeforeRequest only when the transfer sent no request at all
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Connecting.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7614 — Set FailedBeforeRequest only when the transfer sent no request at all

## Goal

`TransferReport.FailedBeforeRequest` is true only for a transfer that sent no request, as its documentation says.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. After a 401 with `Connection: close`, a reconnect that fails reaches `FailedConnectReport` with the flag true, although a request went out. `ManagedEasyTransfer.Parsed.cs:188` then keeps the challenges of the perform before and drops the 401 just received. A redirect hop that cannot connect takes the same path.

## Acceptance criteria

- [x] A test shows the wrong login state after a 401 whose reconnect fails, and curl 8.24.0's next request on the same handle is measured for that case and for a redirect.
- [x] Curl's next request is the same as curl's, and the flag and its documentation agree.
- [x] The BL-7591 and BL-7596 cases still match.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Session lane 1, 2026-12-29. Reproduced for the reconnect; the redirect cases already matched.

- Server `401` with `Connection: close`, reconnect refused, `--retry`: curl 8.24.0 sends its Digest (`nc=00000001`) or Basic answer on the next transfer's first request. Curl sent none. All three now match.
- Redirect hop refused after a login (Digest, `--anyauth` Digest and Basic, and a `302` with no login): Curl already sent curl's requests. The flag was still wrong there and is now false.
- The handler reports the `401`'s challenges as `TransferReport.ChallengesLeftUnanswered`, not in `ResponseHeaders`, because curl's `%header{}` is empty after the failed reconnect.
- The BL-7591 and BL-7596 sequences were measured again and match curl apart from timing lines.
- Outside `touches`: `TransferReport.cs`, `ManagedEasyTransfer.Parsed.cs` and their tests.
- Found, not changed: (1) without `--retry`, curl's `-w` after that failed reconnect still reports the `401` (`%{http_code}` 401, `%{num_headers}` 4, `%{size_header}` 136, `%{num_connects}` 1, `%{num_redirects}` 1, `%{content_type}`); Curl reports `000` and zeros. (2) The proxy's `407` with `Connection: close` and a refused reconnect: curl sends `Proxy-Authorization` (Digest or Basic) on the next transfer's first request; Curl sends none.
## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 61fec8a1 0dc08881 3df08c74 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52632015854 passed
