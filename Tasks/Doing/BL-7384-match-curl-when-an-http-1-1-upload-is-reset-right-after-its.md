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
completed:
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

- [ ] Curl gives curl 8.24.0's exit code for the reset right after the head on Windows, with and without `Expect`.
- [ ] `-v` has curl's `abort upload after having sent N bytes` line after a close and a reset without a response.
- [ ] A reset during a held-up upload over TLS is measured with curl 8.24.0 on Linux and Windows, and Curl ends as curl does.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured by session lane 3 on 2026-12-26 with BL-7363's code: with `--data-binary @file` Curl gives exit 55 for the reset right after the head on Linux, where curl gives 52, and on Windows 55 four times and 56 twice out of six, where curl gives 56 each time.
- A `-T` file that shrinks: curl writes `* client read function EOF fail, only X/Y of needed bytes read` under `-v` beside its exit 26 message; Curl leaves that line out.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: c1dc72db e94a2a05 253bf98e 47f88e4b c271975f.
