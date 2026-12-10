# ADR-1592 — curl-mcp's transfer tool maps the method of an rtsp:// URL to the RTSP request

- **Status:** Accepted
- **Date:** 2026-12-10
- **Task:** BL-6611

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6611.

## Context

Surly's bug report of 2026-12-10 (item 1) showed `transfer` with `url` `rtsp://127.0.0.1:18556/hello.txt` and `method`
`DESCRIBE` sending `OPTIONS * RTSP/1.0` and answering `isError` false, `effectiveMethod` `OPTIONS`. The tool set `method` as
`CURLOPT_CUSTOMREQUEST`, which libcurl, and so Curl's engine, ignores for RTSP: the request is the one
`CURLOPT_RTSP_REQUEST` names (default `OPTIONS`), sent to `CURLOPT_RTSP_STREAM_URI` (default `*`). The schema promised the method
was "sent as given", so the call looked like a success that had done something else.

`curl -X DESCRIBE rtsp://...` sends `OPTIONS *` for the same reason, and that is upstream curl's behaviour (ADR-0169). It stays.
The curl tool has no option that names an RTSP request; only libcurl's `CURLOPT_RTSP_REQUEST` does.

## Decision

For an `rtsp://` URL (any letter case in the scheme) the `transfer` tool reads `method` as an RTSP request:

- `DESCRIBE`, `ANNOUNCE`, `SETUP`, `GET_PARAMETER` and `SET_PARAMETER` set `CURLOPT_RTSP_REQUEST` and set
  `CURLOPT_RTSP_STREAM_URI` to the URL, so the request line is `DESCRIBE rtsp://.../hello.txt RTSP/1.0`.
  `body` is the request body (`ANNOUNCE`, `GET_PARAMETER`, `SET_PARAMETER`); `headers` are sent as for HTTP, so
  `Accept` and `SETUP`'s `Transport` header are carried. A `SETUP` with no `Transport` header fails as libcurl's does.
- `OPTIONS`, and `GET` (the tool's default when `method` is omitted), set `OPTIONS` with the default stream URI `*`, so a call
  that named only an `rtsp://` URL sends exactly the bytes it always did.
- `CURLOPT_CUSTOMREQUEST` is never set for an RTSP URL, so `effectiveMethod` is the method the engine sent.
- `PLAY`, `PAUSE`, `TEARDOWN` and `RECORD` are a tool error: libcurl refuses them without a session ID, a reply to `SETUP` gives
  one, and a single call has no field to carry it (a `Session` header is refused by the engine as a custom header). Any other
  method (`FOO`, `POST`, `HEAD`) is a tool error as well. The error is `InvalidRequest` on `method`, found by the request
  check, so nothing is sent.
- A method that is not an RTSP request names the sendable ones in its message. An `http://` or `https://` URL is unchanged.

## Consequences

`transfer` and `curl -X` differ on an `rtsp://` URL on purpose: `-X` mirrors upstream, `transfer` has fields and says what it
sends. A caller who needs `PLAY` or `TEARDOWN` uses the Curl.Api or Libcurl handle, which keeps a session across calls, or
extends the tool with a session field in a later task. The `method` schema description and the golden `tools/list` files say all this.
