---
id: BL-7384
title: Match curl when an HTTP/1.1 upload is reset right after its head, and say how much was sent
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-25
completed: 2026-12-26
---
# BL-7384 — Match curl when an HTTP/1.1 upload is reset right after its head, and say how much was sent

## Goal

An HTTP/1.1 upload that the server resets or closes unanswered ends with curl 8.24.0's exit code and its `-v` lines, also when the reset comes right after the request head and over TLS.

## Context

Left over from BL-7363, where a reset a second after the head gives curl's exit code on Linux (52) and Windows (56). Measured by session lane 3 on 2026-12-25 with curl 8.24.0 and Curl on Linux and Windows against a server on the same computer that takes the
head and then ends the connection: `curl -sSv -m 10 --http1.1 -H Expect: -T <64 MB file> http://127.0.0.1:<port>/`.

- A reset as soon as the head has arrived: curl 8.24.0 on Windows gives exit 56, `Recv failure: Connection was reset`; Curl gives exit 52, `Empty reply from server`, three times out of three. On Linux both give 52.
- A close or a reset with no response: curl writes `* abort upload after having sent N bytes` before `* Empty reply from server`; Curl leaves that line out.
- Over TLS a reset while the upload is held up is not measured. Curl reports the write's exit 55 there unless an alert came first.

## Acceptance criteria

- [x] Curl gives curl 8.24.0's exit code for the reset right after the head on Windows, with and without `Expect`.
- [x] `-v` has curl's `abort upload after having sent N bytes` line after a close and a reset without a response.
- [x] A reset during a held-up upload over TLS is measured with curl 8.24.0 on Linux and Windows, and Curl ends as curl does.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured by session lane 3 on 2026-12-26 with BL-7363's code: with `--data-binary @file` Curl gives exit 55 for the reset right after the head on Linux, where curl gives 52, and on Windows 55 four times and 56 twice out of six, where curl gives 56 each time.
- A `-T` file that shrinks: curl writes `* client read function EOF fail, only X/Y of needed bytes read` under `-v` beside its exit 26 message; Curl leaves that line out.
- Measured by session lane 3 on 2026-12-26 with curl 8.24.0 (Windows mingw build, Linux OpenSSL build) and Curl against a loopback server that takes the head and then does the step named, a 64 MB file, `-T` and
  `--data-binary`, `-HExpect:`, 4 to 6 runs each. "abort" is `* abort upload after having sent N bytes`.

  | The server | curl on Windows | curl on Linux | Curl before | Curl now |
  |---|---|---|---|---|
  | resets at once, after 20 ms, 1 s or 1 MB | 56 | 52, abort | 52, 55 or 56, no abort | as curl |
  | closes after 1 MB | 52, abort | 52, abort | 52, no abort | as curl |
  | resets over TLS 1.2 or 1.3, at once or while held up | 56, rarely 55 | 56 | 55 | 56, rarely 55 on Windows |
  | answers a 200 that keeps the connection, resets at once | 55 with the body, `* Send failure: ...`, 27 of 36; 56 for the rest | 55 with the body | 55, the body missing | Linux as curl; Windows 55 with the body 2 of 36, 56 for the rest |
  | answers a 200 or 413 head, closes 4 bytes short | 18, abort once | 18, abort once | 18, no abort after the 200 | as curl |
  | closes during the wait for `100 Continue` | 52, `* abort upload` | the same | 52, no abort | as curl |

- The server that "resets at once" shuts its sending side down first (`TcpClient.Close`), so the client can meet a close or a reset. With `Expect` curl itself gives 52 on Windows for it, as Curl does. A server that only resets
  gives 56 for curl and Curl alike on Windows, with and without `Expect`, 6 of 6. Without `Expect`, Curl's `-T` met the close in half of the runs where curl never did, because Curl sent the head alone and
  the file's first piece after it: .NET reads a file on another thread, which counted as a pending read (ADR-0688). The file is now read synchronously, as curl's `fread` is, so the two go out together.
- Curl's `-v` has `* Empty reply from server` after a connection that ends inside the status line, where curl 8.24.0 has only its error message. BL-7402 has it.
- The `-v` line of exit 26 is measured for a `-T` file; curl's `failf` prints the mime reader's text the same way.
- On Windows a reset throws away a response not yet read, so which exit code a 200 or 413 followed by a reset gives is a race for curl too. Curl loses it more often: it starts reading once a write is held up (ADR-1928), curl before each write.
- ADR-1928 has the decision (amendment of 2026-12-26).

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: c1dc72db e94a2a05 253bf98e 47f88e4b c271975f.
- 2026-12-26: Doing -> Done. CI run 52050918179 passed
