# ADR-1983: An HTTP/1 download under --limit-rate writes pieces of at most the rate, from a clock that starts at its first byte

Status: Accepted. Decided by Claude under Stewart's delegation (BL-7385). Amends [ADR-1939](ADR-1939-an-http-2-download-under-limit-rate-writes-its-first-8192-bytes-whole.md).

## Context

curl 8.24.0 (Windows and Linux) against a loopback server, 300000-byte body, `--limit-rate 1K -m 3`, writes and counts 3072 bytes (Windows also: 1024 at `-m 1`, 10240 at `-m 10`).
Curl read 64 KiB, counted all of it and wrote 4096: the reader handed `RateLimitedStream` the whole read, and the stream's clock had started when the output was
opened, before the transfer, which left one second's bytes of allowance.

## Decision

- Under a rate, the HTTP library writes a Content-Length or close-delimited body that is not decoded in pieces of at most the smaller of the rate and 8192, over
  HTTP/1 as over HTTP/2. Only HTTP/2 writes a first piece of 8192 bytes whole (ADR-1939). HTTP/3, a chunked body and a decoded body are unchanged.
- `RateLimitedStream`'s clock starts at its first read or write, as the upload limiter already does.

## Consequences

- The last piece and the `-m` timer can fall close together; under a loaded computer one of three `-m 10` runs gave 9216 where curl gives 10240.
- Rates above 1K over HTTP/1.1 were not compared with curl after the change; curl's 4K and 20K counts are not whole multiples of the rate.
