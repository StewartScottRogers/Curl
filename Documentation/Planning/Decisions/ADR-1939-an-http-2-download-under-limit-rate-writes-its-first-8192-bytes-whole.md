# ADR-1939: An HTTP/2 download under --limit-rate writes its first 8192 bytes whole

Status: Accepted. Decided by Claude under Stewart's delegation (BL-7273).

## Context

curl 8.24.0 for Windows against a loopback h2c server, 300000-byte body, `--limit-rate 1K`: the output file and `%{size_download}` are 8192 after 3 seconds, 10240 after 10 and 18432 after 18. It writes what its first read delivered whole, then 1024 bytes a second. Curl counted the whole frame (16384) and wrote 4096, because `RateLimitedStream` splits every write into one second's worth.

## Decision

- `IUnsplitWriteStream` (Abstractions) lets a protocol ask the output to take one write whole; `RateLimitedStream` implements it and waits afterwards.
- Under a rate, the HTTP library writes a Content-Length or close-delimited HTTP/2 body in pieces: the first of at most 8192 bytes, unsplit, later ones of at most the smaller of the rate and 8192.
- HTTP/1.1, HTTP/3, a decoded body and every other protocol are unchanged.

## Not matched

At 4K curl counted 12372 after 3 seconds and Curl counts 12288; at 20K 63588 and 65536; at 100K (2 seconds) 296960 and about 213000. Those follow curl's flow-control window and read sizes, not measured further here.
