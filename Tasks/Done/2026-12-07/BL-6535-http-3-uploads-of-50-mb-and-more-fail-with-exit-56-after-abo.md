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
completed: 2026-12-07
---
# BL-6535 — HTTP/3 uploads of 50 MB and more fail with exit 56 after about 80 seconds on a lossless loopback, at about 0.65 MB/s

## Goal

A 100 MB `curl --http3-only --data-binary @up100m.bin` upload to an HTTP/3 server completes with exit 0 and a matching hash, at a rate near the download rate, instead of failing with exit 56.

## Context

Found by BL-6483. Against a Kestrel HTTP/3 server on Windows (msquic), loopback, no loss, directly and through a lossless logging UDP proxy: a 5 MB upload takes 7 s, 20 MB takes 30 s and 50 MB takes 56 s (about 0.65 to 0.85 MB/s, against about 3 MB/s for a download), and a 100 MB upload failed 4 of 4 times with `curl: (56) Failure when receiving data from the peer` after 71 to 84 s. The server's body read was aborted at 43 to 50 MB (TaskCanceledException, the request was aborted). A Release build is as slow as Debug, so it is not CPU. No client datagram was above 1200 bytes in any run (BL-6483). Start in the sender: congestion control, pacing and loss recovery of the 1-RTT space under a long upload, and why the connection or stream ends about 80 s in (idle or loss-detection timer, flow control credit, or a peer reset). To reproduce, write a Kestrel file-based app with a POST /up that reads the body and replies with its length and sha256.

## Acceptance criteria

- [x] A 100 MB `--data-binary` upload over loopback with no loss prints the matching length and sha256 and exits 0.
- [x] A focused unit test in the fixed library's own UnitTests project pins the corrected behaviour.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- **Not a regression from 56cafe0862 (BL-6482).** `curl.exe` built at `56cafe0862^` (Release, scratch worktree) failed the same 100 MB upload the same way: exit 56 after 56-57 s, server read aborted at 32-33 MB, `curl: (56) Failure when receiving data from the peer`.
- **Cause: the pacer's bucket was capped at 10 datagrams.** `QuicConnection.SendAsync` waits out each pacing delay with `Task.Delay`, and on Windows a wait shorter than the 15.6 ms system timer period lasts about 15.6 ms. `QuicPacer` refilled the bucket for the time that passed but capped it at `BurstDatagrams` (10 x 1200 bytes), so each wake sent at most 10 datagrams: about 12 KB per 15.6 ms, 0.77 MB/s at best, whatever the congestion window. curl.exe was idle meanwhile (4 s of CPU in a 25 s, 20 MB upload), so it was never CPU. Downloads were not affected because the client sends only small ACK packets.
- **Why the slow upload then died (inferred, not confirmed).** All the datagrams the window allowed were numbered, timed and counted in flight when `TakeDatagramsToSend` built them, then paced out over seconds while the loop received nothing. RTT samples took in that queueing, packets still queued were declared lost and resent, and the ACKs of the server's packets went out seconds late. The connection ended with ConnectionLost (exit 56), most likely msquic's disconnect timeout (16 s with its packets unacknowledged) and then its stateless reset. It is not a time limit: a 100 MB upload with `--limit-rate 700k` and the fix ran 147 s and completed. The structural issue is filed as BL-6536.
- **Fix.** `QuicPacer` now holds the larger of the 10-datagram burst and what the rate fills in one `TimerResolution` (16 ms), as quic-go sizes its burst to its timer. On a long RTT the cap is still the burst; on loopback the congestion window, not the timer, limits sending. BL-6482's 1200-byte packets and ACK trimming are untouched.
- **Test.** `QuicPacerTests.TimeUntilSend_WaitOfOneTimerResolution_SendsAllTheRateFilledInIt`: window 13000, RTT 10 ms, burst spent, 16 ms later 21 datagrams may go (the old cap allowed 10). The other pacer tests and the state's pacing test are unchanged and pass.
- **Measured (Windows 11, Release curl.exe, a throwaway Kestrel HTTP/3 server over msquic on loopback and a C# UDP loss proxy, neither committed).**
  - Before: 20 MB upload 25.0 s; 100 MB upload exit 56 at 77-81 s (server read aborted at 47-49 MB).
  - After: 20 MB upload 2.3 s. 100 MB upload direct, 4 of 4 runs: exit 0, `len=104857600 sha256=a8f18b567dd85718c6416c2314fe851a75cc54de9beb61b157460fcb7e0be68d` (the file's sha256), 5.5-7.1 s (about 16 MB/s). 300 MB upload: exit 0, matching sha256, 12.7 s. 100 MB through the lossless proxy: exit 0, matching sha256, 6.7 s, 91928 client datagrams, largest 1200 bytes. 100 MB through the 3% loss proxy: exit 0, matching sha256, 30.5 s, largest 1200. 20 MB download through the 3% loss proxy: 5 of 5 `[0 dl=20000000]` in 2.9-3.0 s, sha256 matching the server's pattern, largest client datagram 1200 bytes (about 4100 datagrams dropped each way).
- **Tests run.** `dotnet build Curl.slnx -warnaserror` clean. Fast tests, one project at a time: `Curl.Quic.UnitTests` 526 (FitnessStd301Tests and FitnessStd329Tests among them), `Curl.Conformance.Http3Server.UnitTests` 70, `Curl.Http3.UnitTests` 366, `Curl.Networking.UnitTests` 5479 (33 skipped), `Curl.Extended.Protocol.WebTransport.UnitTests` 99: all green. CI runs the rest.
- **Not measured.** Linux and macOS (no HTTP/3 server host here); a Debug build after the fix (Release only); no reference curl timing (Windows' own curl has no HTTP/3).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 42149c36 96b8381b efc6e1b7.
- 2026-12-07: Doing -> Done. 100 MB HTTP/3 upload completes in about 6 s with the right sha256; the pacer's bucket now covers a timer tick
