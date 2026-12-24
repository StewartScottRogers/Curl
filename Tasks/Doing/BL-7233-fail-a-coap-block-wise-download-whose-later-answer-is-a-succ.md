---
id: BL-7233
title: Fail a CoAP block-wise download whose later answer is a success without Block2 instead of writing that block alone
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Blockwise/CoapBlockwiseTransfer.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitTests/Blockwise]
requirement: none
created: 2026-12-23
completed:
---
# BL-7233 — Fail a CoAP block-wise download whose later answer is a success without Block2 instead of writing that block alone

## Goal

A CoAP Block2 download never ends with exit 0 and only part of the representation.

## Context

Found while working BL-7162; read in the code, not measured. `CoapBlockwiseTransfer.ReceivePayloadAsync` loops while the response carries Block2. When the answer to a later block request is a 2.05 without Block2, the loop ends and that response is returned as it is: the blocks already joined are dropped and only its payload is written, with exit 0.
An error answer (4.xx) there is pinned as the response today (`ExecuteAsync_AnErrorInsteadOfTheNextBlock_IsTheResponse`), with exit 0 and only the error payload.

## Acceptance criteria

- [ ] A test replays a success without Block2 in place of block 1 and the transfer ends non-zero, or writes a complete representation, as RFC 7959 allows.
- [ ] The behaviour for an error answer in place of a later block is decided and recorded.
- [ ] The library stays inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Stopped for a reboot, 2026-12-23. Done: failing tests written (Blockwise/CoapBlockwiseTransferTests.cs and Observe/CoapObservationTests.cs); no product code changed. Untested: the tests have never run (the run never got a build slot). Next step: run the Coap unit tests and see them fail, then in CoapBlockwiseTransfer.ReceivePayloadAsync, when a later answer has no Block2 after blocks were joined, set a DownloadStoppedEarly message "CoAP server answered C.DD without Block2 after N bytes: the download is incomplete" and return that response; CoapProtocolHandler fails it with exit 56 (-f keeps 22), and CoapObservation.WholeOf throws CoapException(RecvError). Record the decision (success and error answers alike) in ADR-1818, update Internals.md.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 00a61d4d 6e7315c4 67b50437.
