---
id: BL-6535
title: HTTP/3 uploads of 50 MB and more fail with exit 56 after about 80 seconds on a lossless loopback, at about 0.65 MB/s
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary]
requirement: none
created: 2026-12-07
completed:
---
# BL-6535 — HTTP/3 uploads of 50 MB and more fail with exit 56 after about 80 seconds on a lossless loopback, at about 0.65 MB/s

## Goal

A 100 MB `curl --http3-only --data-binary @up100m.bin` upload to an HTTP/3 server completes with exit 0 and a matching hash, at a rate near the download rate, instead of failing with exit 56.

## Context

Found by BL-6483. Against a Kestrel HTTP/3 server on Windows (msquic), loopback, no loss, directly and through a lossless logging UDP proxy: a 5 MB upload takes 7 s, 20 MB takes 30 s and 50 MB takes 56 s (about 0.65 to 0.85 MB/s, against about 3 MB/s for a download), and a 100 MB upload failed 4 of 4 times with `curl: (56) Failure when receiving data from the peer` after 71 to 84 s. The server's body read was aborted at 43 to 50 MB (TaskCanceledException, the request was aborted). A Release build is as slow as Debug, so it is not CPU. No client datagram was above 1200 bytes in any run (BL-6483). Start in the sender: congestion control, pacing and loss recovery of the 1-RTT space under a long upload, and why the connection or stream ends about 80 s in (idle or loss-detection timer, flow control credit, or a peer reset). To reproduce, write a Kestrel file-based app with a POST /up that reads the body and replies with its length and sha256.

## Acceptance criteria

- [ ] A 100 MB `--data-binary` upload over loopback with no loss prints the matching length and sha256 and exits 0.
- [ ] A focused unit test in the fixed library's own UnitTests project pins the corrected behaviour.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 42149c36 96b8381b efc6e1b7.
