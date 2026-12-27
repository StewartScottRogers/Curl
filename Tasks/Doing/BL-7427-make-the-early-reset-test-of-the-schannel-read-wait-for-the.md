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
completed:
---
# BL-7427 — Make the early reset test of the Schannel read wait for the posted read

## Goal

The test `AuthenticateAsClientAsync_SchannelInsecureResetAtOnceAfterTheHandshake_TheFailedSendFindsTheFailedReceive` gives the same result on every run.

## Context

CI run 52071994868 failed on Linux on 2026-12-27 at 05ad8819c4: "a read is posted before the caller asks for one: expected True, actual False". The same test passed in run 52070601719. It came with BL-7416 (bbbe976e5b). By reading only: `HasPendingRead` looks at one moment, and the posted read can just have completed on data of the handshake, such as session tickets, before the next one is posted.

## Acceptance criteria

- [ ] The Notes name the cause, and say whether the test or the product was at fault, with the evidence.
- [ ] The test passes 500 runs in a row with the processor busy, still checks what its name says, and still fails without the fix of BL-7416.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Linux half, test at fault: `HasPendingRead` looked at one moment, which can fall between a posted read completing and the next one being posted. Reproduced on Windows by looking 300 ms later (expected True, actual False). The check is gone; the assertion that the read after the failed send is the failed receive still fails without either half of BL-7416 (the catch, or the early read). The server stream now stays open to the end, so only the reset ends the read.
- Windows half, still open (CI run 52076637893, quality shard 3): the read was posted, and the caller then got an IOException that was not MissingCloseNotifyException. Cause not yet known.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 76cc8ee2 f049f5f4 c271975f.
