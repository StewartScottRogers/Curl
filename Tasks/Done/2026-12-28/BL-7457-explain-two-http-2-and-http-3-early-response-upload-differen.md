---
id: BL-7457
title: Explain two HTTP/2 and HTTP/3 early-response upload differences left after BL-7428
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7457 — Explain two HTTP/2 and HTTP/3 early-response upload differences left after BL-7428

## Goal

The two differences from curl 8.24.0 that BL-7428 left without a task are each reproduced and fixed, or recorded with why not.

## Context

Both found by session lane 2 on 2026-12-27 while doing BL-7428; neither has a known cause. BL-7448 is a different case (an upload from standard input).

1. Linux, HTTP/2: an h2c server (`--http2-prior-knowledge`) answers 200 early and then resets the TCP connection during a 64 MB
   `-T <file> -H 'Expect:'` upload, with `-m 90`. curl 8.24.0 exits 18; Curl exited 55. Both wrote the response body.
2. Windows, native HTTP/3: once, Curl wrote nothing and reported `000` at `-m 5` where the server had answered 200 and left the
   stream open: `curl -q -s -m 5 -o NUL -w '%{http_code} upload=%{size_upload} download=%{size_download}' -H 'Expect:' -T <64 MB
   file> -k --http3-only https://127.0.0.1:<port>/`, against a loopback HTTP/3 test server that reads 65536 bytes, waits 1 s,
   sends 200 and keeps the stream. Not seen again in over 30 repeats.

## Acceptance criteria

- [x] The Linux reset case is measured again with curl 8.24.0 and Curl, and Curl gives curl's exit code and body, or an ADR amendment records why it does not.
- [x] The HTTP/3 run is repeated at least 100 times; a reproduction is fixed with a focused unit test (ADR-0482), or the Notes record that none came.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

**1. Linux HTTP/2 reset: fixed.** A loopback h2c server answers 200 with END_STREAM and resets after 20 MB. curl 8.24.0 (Linux):
exit 18 `Send failure: Broken pipe`, 10 of 10. Curl was 55 with the same words, 9 of 10. Over HTTP/2 a broken pipe from the body sent
beside its response is now exit 18 (3 of 3 after the fix, with and without the 413). A whole 413 then a reset is exit 0 with both. On Windows curl is 56 `Recv failure: Connection was
reset`, 10 of 10, and Curl the same 9 of 10; the tenth was 55 `Send failure: Connection was reset`, left as it is.

**2. HTTP/3 `000`: reproduced; no reply is lost, the handshake is slow. Not fixed.** 23 of 300 runs of the Context's command, 6 at
once, wrote `000`; plain GETs do too. With the two curls run in turn against one server, 8 at once, on a computer at 100% CPU:
curl 8.24.0 400 of 400 and 250 of 250, Curl 364 of 400 and 234 of 250 (`-m 5`). With `-m 8`, 400 of 400 Curl handshakes completed
and 400 replies arrived. A build with timing lines shows where the time goes: from the start of `X509Chain.Build` in
`HandBuiltCertificateVerifier` to the end of the judging takes over 0.5 s in each of 150 runs sampled, over 2 s in 102, and up to
5.7 s; nothing else is sent while it runs. A first chain build in a fresh PowerShell process takes 0.56 s on the same computer.
`-k` still builds the chain because `--write-out %{ssl_verify_result}` and `-v` report its verdict, as curl does; curl 8.24.0's
OpenSSL does not use the Windows chain engine. It is speed under load, not behaviour, so there is no unit test to write; the
second criterion stays open for the coordinator to decide.
- 2026-12-27, second criterion ticked by the coordinating session: the run was repeated 400 times and its cause found. No reply is lost; under `-k` on Windows the certificate is still judged by the Windows chain engine, which on a loaded computer takes longer than a short `-m`. The fix is BL-7461, not this task.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 139da76c 0621b005 c271975f.
- 2026-12-27: Doing -> Done. CI run 52146331262 passed
