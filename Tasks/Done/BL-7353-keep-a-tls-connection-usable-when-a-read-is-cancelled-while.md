---
id: BL-7353
title: Keep a TLS connection usable when a read is cancelled while it answers the server
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientStream.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientStream.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7353 — Keep a TLS connection usable when a read is cancelled while it answers the server

## Goal

A cancelled read of a hand-built TLS connection leaves the connection as it was, also when the cancel falls while the read is answering the server.

## Context

Left over from BL-7336, which keeps the bytes of a record whose read is cancelled. The QUIC receive loop cancels a read whenever one of its timers is due, and a read also writes in these cases. Found by reading the code; none has been seen to happen.

- `Tls13ClientStream`: the answer to a CertificateRequest after the handshake is cancelled part way through sending it.
- `Tls12ClientStream`: a renegotiation is cancelled after its first message, and its handshake is lost.
- Either stream: the fatal alert of a refused record is cancelled. The failure is kept already, so only the alert is lost.

A MASQUE proxy would have to ask for a certificate, or renegotiate, during the tunnel for the first two to matter.

## Acceptance criteria

- [x] A read cancelled during each of the first two cases above is followed by a read that carries on, or Notes show that it cannot be cancelled there.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed by "fix(tls): BL-7353 keep a connection usable when a read is cancelled while it answers the server". No ADR.

- Cause: a read handed its cancellation to all it did with a record, so a cancel could stop an answer after its record sequence number was used, or lose a renegotiation's handshake.
- Now only waiting for a record can be cancelled. What is done with a whole record is a `RecordAnswer` that runs to its end: a cancelled read stops waiting for it, and the next read finishes it first. So a cancelled read neither loses nor reuses a sequence number. The third case, the alert of a refused record, is corrected the same way.
- `Dispose` disposes the transport before the keys, so an answer still running sends nothing under zeroed keys.
- Not changed: an application write that its own caller cancels still breaks the connection.
- Tests: `CancelledRecordAnswerTests`. `Curl.Tls.UnitTests` 1683 passed, 0 failed on Windows and on Linux (WSL). On Windows also `Curl.Networking.UnitTests` 7672, `Curl.Console.UnitTests` 4024 and `Curl.Conformance.UnitTests` 4716 passed, 0 failed.
- Gates: measured from `Curl.Tls.UnitTests` alone, every changed member is inside them. Three members this task did not change are not fully covered by those tests alone: `Tls13ClientHelloBuilder.BuildSessionTicket`, `ClientHelloProfile.Tls12ExtensionOrder` and a lambda in `Tls12ClientHelloBuilder.InOrder`. The gate criterion stays unticked until CI's quality job, which adds the other projects' tests, passes.

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: e9b6cb8a 47f88e4b c271975f.
- 2026-12-26: Doing -> Done. CI run 52015771372 passed
