# ADR-1710: One receive at a time reads an HTTP/2 proxy tunnel, and writes wait for window without reading

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7072. It adds to ADR-0408 and ADR-1686.

## Context

An upload reads and writes its connection at the same time: the handler watches for an early response while it sends the body. Over a
socket or TLS that is allowed. The `--proxy-http2` tunnel had one HTTP/2 connection under both, and a write that ran out of
flow-control window read the proxy's frames itself. With a read already waiting, that was a second read of the proxy's TLS stream:
the run ended with exit 2, `This method may not be called when another read operation is pending.`, or, when the other side won the
WINDOW_UPDATE, the write waited until `-m`, exit 28 (both measured on a 1 MB `-T`). Three more faults had the same root: the answer to
a PING or SETTINGS could be a second write beside the upload's, a cancelled read could lose part of a frame, and the windows were
changed from two threads.

## Decision

- **The tunnel owns its receive.** At most one runs, reading one frame. A read with no data and a write with no window both wait for
  that same one (`JoinReceive`), and look again when it ends. A caller that is cancelled stops waiting; the receive goes on, so no
  part of a frame is lost.
- **Frames are read only while somebody waits for one**, not by a pump that always runs. A proxy that sends to a tunnel nobody reads is
  held back by TCP instead of filling memory, and nothing runs in the background of an idle connection.
- **A wake-up cannot be missed.** The windows, the kept data and the running receive are used under one turn. A write joins the receive
  before it gives up the turn in which it saw no window, and a frame is handled only under the turn.
- **Nothing on the receive side waits for a send.** `Http2TunnelFrameConnection` queues what `Http2Connection` writes and sends it in
  order behind it; only the write whose DATA it is waits for it. So when both directions are full, what the proxy sends is still
  read, which is what frees it to read again. The queue holds one write's window of DATA and the small control frames. More than 1000
  unread PING and SETTINGS acknowledgements end the tunnel, nghttp2's own limit.
- **A write without window keeps the DATA that comes meanwhile without limit**, as before. The alternative, a bounded buffer, stops
  the frames that carry the window, or the peer, and so can deadlock.
- **What the proxy does while a write waits:** END_STREAM ends the reads only, and the write goes on (RFC 9113 section 8.5, a half-close);
  RST_STREAM with an error, a GOAWAY that refuses the stream, a break of HTTP/2 and the end of the connection fail the write with
  `HttpProxyTunnelEndedException`, exit 56; RST_STREAM with NO_ERROR drops the rest of the write; a GOAWAY that covers the stream
  changes nothing.
- **A tunnel reset during an upload is exit 56 for an http and an https target.** curl 8.24.0 (OpenSSL 3.5.10, Linux) with an http
  target gives 56 with `HTTP/2 stream 1 reset by server (error 0x8 CANCEL)` every time. With an https target its answer depends on
  which call meets the reset first: 56 with the same text when it is the read, 55 with `OpenSSL SSL_write: ... errno 0` when it is the
  write (6 of 8 runs). Curl gives the 56, the one that does not vary and that names the cause.

## Consequences

- `Curl.Http2`'s `Http2Connection` stays as it is, one caller at a time, and never waits when the tunnel calls it.
- Disposing the tunnel cancels its receive and sends and waits for them before it closes the proxy's connection.
- `Record-CurlExchange.ps1 -Http2 -Http2ResetCode <n> -RespondAfterBodyBytes <bytes>` measures a tunnel reset during an upload.
