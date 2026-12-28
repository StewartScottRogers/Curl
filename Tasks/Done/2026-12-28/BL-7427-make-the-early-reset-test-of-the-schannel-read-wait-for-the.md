---
id: BL-7427
title: Make the early reset test of the Schannel read wait for the posted read
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.EarlyReset.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7427 — Make the early reset test of the Schannel read wait for the posted read

## Goal

The test `AuthenticateAsClientAsync_SchannelInsecureResetAtOnceAfterTheHandshake_TheFailedSendFindsTheFailedReceive` gives the same result on every run.

## Context

CI run 52071994868 failed on Linux on 2026-12-27 at 05ad8819c4: "a read is posted before the caller asks for one: expected True, actual False". The same test passed in run 52070601719. It came with BL-7416 (bbbe976e5b). By reading only: `HasPendingRead` looks at one moment, and the posted read can just have completed on data of the handshake, such as session tickets, before the next one is posted.

## Acceptance criteria

- [x] The Notes name the cause, and say whether the test or the product was at fault, with the evidence.
- [x] The test passes 500 runs in a row with the processor busy, still checks what its name says, and still fails without the fix of BL-7416.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Linux half, test at fault: `HasPendingRead` looked at one moment, which can fall between a posted read completing and the next one being posted. Reproduced on Windows by looking 300 ms later (expected True, actual False). The check is gone; the assertion that the read after the failed send is the failed receive still fails without either half of BL-7416 (the catch, or the early read). The server stream now stays open to the end, so only the reset ends the read.
- The second failure (read posted, then a plain IOException; CI runs 52076637893 on Windows and 52081967008 on Linux), test at fault, cause found: the old server disposed its `SslStream` as soon as its handshake ended, so the client's posted read could complete with 0 bytes before the reset. SslStream's zero-byte read then took that empty chunk without marking the transport ended, the chain ended (`HasReadAheadBytes` false), and the next read met the reset directly, so `MetByTheReadAhead` gave null. Proved by making the old test wait for that 0-byte read before `Reset()`: 50 of 50 failed with `System.IO.IOException: The connection was reset.` where MissingCloseNotifyException was expected. With the server held open the posted read can only end by the reset, whose failure leaves the faulted read in place, so the product words it.
- Checks: 500 runs with six spinning threads passed; fails without the catch and without the early read of BL-7416; 7791 Networking tests passed; gates 0 failing members; format clean.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 76cc8ee2 f049f5f4 c271975f.
- 2026-12-27: Doing -> Done. CI run 52086442952 passed
