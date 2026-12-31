---
id: BL-7639
title: Report -w values as curl does when the second CONNECT of an authentication retry fails
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7639 — Report -w values as curl does when the second CONNECT of an authentication retry fails

## Goal

After an authentication retry whose second CONNECT fails, `-w` prints what curl 8.24.0 prints.

## Context

A review of BL-7622's `WithWhatIsLeftOf` (`HttpProtocolHandler.Connecting.cs`): `--anyauth -u u:p -x http://proxy https://host/`, the origin answers 401 with `Connection: close` and the proxy refuses the second CONNECT with 403. Curl keeps `http_code` 401 and drops the refused reply's bytes from `size_header`. STD-455 reports 000 for a redirect hop that fails in its CONNECT. Also check the kept proxy challenges in `HttpProtocolHandler.FirstAuthorization.cs` (answered for any scheme, a closed connection's NTLM Type 2 included).

## Acceptance criteria

- [x] curl 8.24.0 is measured on the case, and the measurement is in Notes.
- [x] Focused unit tests in `Curl.Original.Protocol.Http.UnitTests` pin `%{http_code}`, `%{size_header}` and `%{num_headers}` as measured when the second CONNECT fails.
- [x] The kept-proxy-challenges note is fixed with a test, or filed as its own task.
## Notes

Measured with curl 8.24.0, `--anyauth -u u:p -p -x http://127.0.0.1:<port> http://h.invalid/` (a forced tunnel, so no TLS server is needed), the origin's 401 with `Connection: close`. First CONNECT reply 47 bytes, 401 head 130.

| Second CONNECT | http_code | http_connect | size_header | num_headers | exit |
| --- | --- | --- | --- | --- | --- |
| 403, two headers, 67 bytes | 000 | 403 | 244 (all three heads) | 2 | 7 |
| no reply | 000 | 200 | 177 | 5 (the 401's) | 56 |
| `garbage` | 000 | 200 | 186 (its first line counted) | 0 | 8 |
| 403, `--suppress-connect-headers` | 000 | 403 | 203 (bytes still counted) | 5 | 7 |
| 200, then 200 | 200 | 200 | 262 (both CONNECT replies) | 1 | 0 |

content_type, http_version, size_request and num_connects 2 are the answered exchange's.

Fixed in 48d1dffa4a, the successful retry included, which dropped the second CONNECT's bytes. Curl then matched each row but `garbage`'s num_headers (5, not 0); filed separately. Not measured: a TLS handshake failing after the second CONNECT, and an HTTPS proxy failing before it (no CONNECT sent; Curl would report 000 there).

Kept proxy challenges: an NTLM or Negotiate token now drops to the bare scheme, so the next transfer starts a new handshake. Decided without measuring curl: the token belongs to a closed connection. No ADR.

Checks: Http 3986 passed, Console 4406, Conformance 4725; Measure-CodeQuality on Http 0 failing members; format clean.

Measured with curl 8.24.0, `--anyauth -u u:p -p -x http://127.0.0.1:<port> http://h.invalid/` (a forced tunnel, so no TLS server is needed), the origin's 401 with `Connection: close`. First CONNECT reply 47 bytes, 401 head 130.

| Second CONNECT | http_code | http_connect | size_header | num_headers | exit |
| --- | --- | --- | --- | --- | --- |
| 403, two headers, 67 bytes | 000 | 403 | 244 (all three heads) | 2 | 7 |
| no reply | 000 | 200 | 177 | 5 (the 401's) | 56 |
| `garbage` | 000 | 200 | 186 (its first line counted) | 0 | 8 |
| 403, `--suppress-connect-headers` | 000 | 403 | 203 (bytes still counted) | 5 | 7 |
| 200, then 200 | 200 | 200 | 262 (both CONNECT replies) | 1 | 0 |

content_type, http_version, size_request and num_connects 2 are the answered exchange's.

Fixed in 48d1dffa4a, the successful retry included, which dropped the second CONNECT's bytes. Curl then matched each row but `garbage`'s num_headers (5, not 0); filed separately. Not measured: a TLS handshake failing after the second CONNECT, and an HTTPS proxy failing before it (no CONNECT sent; Curl would report 000 there).

Kept proxy challenges: an NTLM or Negotiate token now drops to the bare scheme, so the next transfer starts a new handshake. Decided without measuring curl: the token belongs to a closed connection. No ADR.

Checks: Http 3986 passed, Console 4406, Conformance 4725; Measure-CodeQuality on Http 0 failing members; format clean.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 8ddcd523 32220889 05b8079a.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
