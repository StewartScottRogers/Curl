---
id: BL-7601
title: Give the Windows TLS settings decision its own number and match two Schannel failure texts
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Documentation/Planning/Decisions, Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7601 — Give the Windows TLS settings decision its own number and match two Schannel failure texts

## Goal

Each decision has one number, and two Schannel failure texts are curl 8.24.0's.

## Context

1. BL-7587 and BL-7590 were written at the same time and both used ADR-2037. The proxy header count decision was pushed first and keeps it; the Windows TLS settings decision becomes ADR-2042.
2. Found by lane 6 in BL-7590: the `SslStream` path writes the aborted-receive line twice under `-v`.
3. Found there too: with `-k` over TLS 1.2 and no certificate, against a .NET server that refuses, Curl says `SEC_E_DECRYPT_FAILURE`; curl 8.24.0 said `Recv failure: Connection was aborted` in 25 of 25 runs. BL-7389's note says otherwise.

## Acceptance criteria

- [x] `ADR-2042` holds the Windows TLS settings decision; every reference in code, tests, documents, the index and BL-7590's file that means it says 2042, and those that mean the proxy header count still say 2037.
- [x] Points 2 and 3 are measured with curl 8.24.0's Schannel build, several runs each, and Curl writes the same lines and exit code; BL-7389's case is measured again, and the difference is explained in Notes.
- [x] Unit tests pin both texts on Windows.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Point 1: 9536a4d308. Only comment lines changed in the code.
- Points 2 and 3: commit `fix(tls): BL-7601`. Measured on Windows with curl 8.24.0 (Schannel, PortableGit 2.98.0-rc2) and Curl's native build, `-v --http1.1`, no client certificate, against .NET servers on loopback; the figures are in ADR-1558's addition. No certificate store, registry value or policy was changed.
- Point 2, cause: `SslStreamConnection` reported the aborted receive, and the HTTP handler that reports the failure wrote it again. Now it is written once, followed by curl's `schannel: recv returned error 56`, 20 of 20 runs. The hand-built connection wrote the text once and now adds that line too (unit test only).
- Point 3, cause: Curl's read-ahead under `-k` always took the alert, while curl loses it when its request has met the server's reset before it reads. Kestrel and a server that closes with its alert: curl aborted receive 59 of 60, Curl before `SEC_E_DECRYPT_FAILURE` 60 of 60, now aborted receive 60 of 60; exit 56 throughout.
- BL-7389's case, measured again: with a reset 3 s after the alert both say `SEC_E_DECRYPT_FAILURE`, as BL-7389 noted. For "at once" curl depends on milliseconds: with a reset 0 or 1 ms after the alert it is exit 55 `Send failure: Connection was reset` (20 of 20), at 2 ms `SEC_E_DECRYPT_FAILURE` in 8 of 10, and at 5 to 20 ms in 30 of 30. BL-7389's 20 of 20 fits a server that reset a few milliseconds after its alert; that server is gone, so this is inferred.
- Curl still differs from curl, all of it on loopback:
  - TLS 1.2, `-k`, a close 5 to 20 ms after the alert: Curl now says aborted, curl `SEC_E_DECRYPT_FAILURE`. This is new, and the price of point 3: Curl sends its request later after the handshake than curl does.
  - TLS 1.2, a reset at once: Curl exit 56, curl exit 55; with `-k` and a reset 5 to 20 ms later Curl says aborted, curl `SEC_E_DECRYPT_FAILURE`. Both are as before.
  - `--cacert`, a close 50 or 200 ms after the alert: Curl says aborted, curl names the status. The cause is `AlertResetWait` (250 ms). With 20 ms, tried and not kept, Curl matched 20 of 20 at 200 ms and 16 of 20 at 50 ms.
  - `--cacert`, TLS 1.3, Kestrel: Curl names the status 20 of 20, curl says aborted 20 of 20.
  - Through an HTTPS proxy: Curl nearly always says aborted (BL-5388); curl names the status 12 of 12 with `-k` and 12 of 12 with `--cacert` when the server resets 3 s later.
- Checks: build with 0 warnings, 72,735 fast tests and 25 Integration tests of Curl.Networking passed. Measured from Curl.Networking's own tests, no member this task changed is outside a gate; the ten listed are untouched members.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: bd772de3 35b00b01 72016744 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52572380273 passed
