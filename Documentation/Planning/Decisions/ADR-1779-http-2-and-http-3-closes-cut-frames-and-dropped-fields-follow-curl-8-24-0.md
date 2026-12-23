# ADR-1779: HTTP/2 and HTTP/3 closes, cut frames and dropped fields follow curl 8.24.0

- Status: Accepted
- Date: 2026-12-23
- Decided by Claude under Stewart's delegation

## Context

BL-7048 (fitness findings STD-565, 569, 570, 571). Measured with curl 8.24.0 through
`Record-CurlExchange.ps1`.

## Decision

- A peer that closes before any body byte of an HTTP/2 stream is exit 16; after one, exit 18.
  This holds for `-I` too, so the BL-5468 reading that a close after the head ends an `-I`
  response is dropped: curl 8.24.0 exits 16.
- The bytes of a cut DATA frame are written (`Http2TruncatedFrameException`).
- HTTP/2 and HTTP/3 field values holding a control character other than a tab are dropped.
  HTTP/3 alone also drops a value with an outer space or tab, and the `content-length` of a 1xx
  head or of trailers; HTTP/2 fails a `content-length` in a 1xx head, or in trailers when the head
  had one or was a 204, with exit 92.
- A PRIORITY frame depending on itself is ignored; a HEADERS frame's self-dependency stays refused
  (not measured).
- A request body piece handed to an HTTP/2 or HTTP/3 stream counts as uploaded before the write
  returns, so `%{size_upload}` is not 0 when `-m` passes while flow control holds it. curl counts
  its own 128 KiB buffering (130920 of a 1 MiB body where the request head is 152 bytes); Curl
  counts the pieces it handed over, so the number differs. A download counts when it arrives, so
  the `-m` message agrees with `%{size_download}` under `--limit-rate`.
