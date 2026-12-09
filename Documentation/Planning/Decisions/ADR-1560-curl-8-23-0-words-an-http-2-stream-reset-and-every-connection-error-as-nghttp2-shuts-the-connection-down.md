# ADR-1560: Curl 8.23.0 words an HTTP/2 stream reset and every connection error as nghttp2 shuts the connection down

Status: Accepted. Decided by Claude under Stewart's delegation. Supersedes the -902 and `was not closed cleanly` wording of ADR-0969, ADR-0159, ADR-0900 and ADR-0906 for the targeted curl 8.23.0.

## Context

STD-359 (BL-6514): the outside fitness review measured curl 8.23.0 against Curl. curl 8.23.0's `lib/http2.c` differs from 8.18.0, which the earlier ADRs measured:

- `http2_handle_stream_close` prints `HTTP/2 stream %d reset by %s (error 0x%x %s)`, the error in lower-case hexadecimal and named by `nghttp2_http2_strerror`, where 8.18.0 printed `was not closed cleanly: NAME (err N)`. The exit codes are unchanged (92 for any error code).
- `cf_h2_on_invalid_frame_recv` returns 0, so nghttp2 shuts the connection down itself and the callback no longer fails; the last message is `nghttp2 shuts down connection with error N: NAME` (exit 16), where 8.18.0 printed `nghttp2 recv error -902: The user callback function failed`.
- The "closed cleanly" message has one space after `getting`; 8.18.0 printed two.

## Decision

`HttpTransferMessages.Http2StreamResetByServer` words a server reset as in 8.23.0, and `Http2StreamConnection` words every connection error as `Http2ShutsDownConnection`; the `-902` text is gone. A SETTINGS INITIAL_WINDOW_SIZE above 2^31 - 1 and a WINDOW_UPDATE overflow both report error 3: FLOW_CONTROL_ERROR (RFC 9113 section 6.5.2). Amended by BL-6574 (STD-359 re-fix): the first text here, PROTOCOL_ERROR for the SETTINGS case, followed a wrong expectation in the review and is withdrawn.

## Consequences

The texts follow curl 8.23.0's source and the review's measurement; no curl 8.23.0 with nghttp2 was available to re-measure locally (Windows' own curl 8.23.0 is built without HTTP/2). `FitnessStd359Tests` pins the four reviewed cases.
