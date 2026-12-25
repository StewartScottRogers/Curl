# Curl.Original.Protocol.Rtsp.UnitLibrary

Phase 5.

Real Time Streaming Protocol. HTTP-like syntax, stateful sessions with CSeq tracking.

**URL schemes:** `rtsp`

This library may reference `Curl.Protocol.Abstractions.UnitLibrary` and nothing
else horizontal. Referencing another protocol library is a build break, and
`Curl.Protocol.Abstractions.UnitTests` fails if one appears.

Never construct a `Socket`, `SslStream` or `HttpClient` here. Take `IConnection`
so the tests in the matching `.UnitTests` project can drive this code from a
recorded byte stream with no network.

A failed connect writes `closing connection #N` and ends with the connector's own failure,
except under `-f` (not `--fail-with-body`) when a proxy refused the CONNECT with 400 or
above: exit 22, `The requested URL returned error: <status>`, or `HTTP response code said
error` after a `407`'s authentication problem. `ConnectTarget.FailsOnHttpErrorStatus` tells
the connector which `-v` line to write (measured against curl 8.22.0, BL-6086).

A reply whose `Connection` header names `close` has its connection shut down after the transfer, so the
next URL connects anew (STD-542).

Diagnostic log (`--log-level`, ADR-0222, BL-929): `RtspTransferLog` writes under the
`rtsp` component - the request's method and `CSeq` and the reply's status, `CSeq` and
session ID (`info`), each reply header's name (`verbose`), a head the server closed before
its blank line (`warning`) - and, for every transfer, its end: bytes and milliseconds at
`info`, or its `CurlExitCode` at `error`. Header values and credentials are never written.

Interleaved RTP (BL-2477, ADR-0612): `RtspInterleavedFrameFilter` splits each `$` frame out of
the bytes read before a reply, or during a `RECEIVE` (`RtspProtocolHandler.ReceiveAsync`), and
hands it whole to the `IRtspInterleaveSink` injected into `RtspProtocolHandler`. With none, frames
before a reply are skipped as the curl tool skips them, and a `RECEIVE` writes its frames to the
body output (`RtspStreamInterleaveSink`). A sink that takes too few bytes fails with 23. Only a channel a
reply's `Transport: ...interleaved=a-b` set up (`RtspSessionState.AcceptTransport`, libcurl's `rtp_channel_mask`) is a
frame; a `$` on another is a stray byte. Frames after a reply's body go to the sink, and a frame cut off by a read is
kept as `RtspSessionState.CarriedBytes` for the connection's next request. A `RECEIVE` takes one read and stops unless a
frame is left incomplete (BL-2787). A libcurl `RECEIVE` leaves its connection in the pool and reports the session ID and `CSeq` counters (BL-5291).

libcurl requests (BL-2751, ADR-0691): `RtspProtocolHandler` takes optional `RtspRequestSettings`
(kind, stream URI, `Transport`, session ID, client `CSeq`, body) and an `RtspSessionState` the
engine keeps on the easy handle, so a later perform continues the `CSeq` and session ID.
`RtspRequestPlan` turns the settings into what `lib/rtsp.c` 8.22.0 sends; with no settings the
tool's `OPTIONS *` is unchanged. A `SETUP` with no `Transport` fails with 43; there is no
session-ID refusal in 8.22.0.

Reply bodies (BL-2789): a libcurl `DESCRIBE` or `GET_PARAMETER` writes its reply body to the body
output (the libcurl write callback), the kinds `lib/rtsp.c`'s `rtsp_do` clears `no_body` for
(`RtspRequestPlan.WritesReplyBody`), and a libcurl `OPTIONS` unless `CURLOPT_NOBODY` is set (BL-6293); every other kind and the tool's `OPTIONS *` read and discard it.

Redirects (upstream test3233, BL-6279): a reply's first non-empty `Location` is the report's `RedirectUrl`
(`RtspRedirectLocation`: an absolute value as sent, any other resolved against the request URL), so
`CURLOPT_FOLLOWLOCATION` follows it. `RtspSessionState` remembers the origin (scheme, host and port) a session ID was
learned from, and a request to another origin sends no `Session` header unless `SendsCredentialsToOtherOrigins`
(`CURLOPT_UNRESTRICTED_AUTH`) is set, as `rtsp_do` in curl 8.23.0; an ID the caller set carries no origin and goes everywhere.

Against curl 8.24.0 (BL-7018, ADR-1724): the tool's `OPTIONS *` sends no `Range`, but judges its reply against `-C`
(`RtspResumeCheck`: 33 unless the reply has a `Content-Range`, a `Content-Length` equal to the offset, or is a `416`);
`--fail-with-body` writes the body and then fails with 22; a `204` or `304` has no body; after a 1xx, bytes that cannot
begin `RTSP/` fail with 8 as soon as they arrive; the status line is read as soon as it ends; and a failed request
reports `%{size_request}` unless the send itself failed.
