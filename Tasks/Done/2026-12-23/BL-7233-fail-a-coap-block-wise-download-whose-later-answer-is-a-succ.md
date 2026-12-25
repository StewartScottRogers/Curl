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
completed: 2026-12-23
---
# BL-7233 — Fail a CoAP block-wise download whose later answer is a success without Block2 instead of writing that block alone

## Goal

A CoAP Block2 download never ends with exit 0 and only part of the representation.

## Context

Found while working BL-7162; read in the code, not measured. `CoapBlockwiseTransfer.ReceivePayloadAsync` loops while the response carries Block2. When the answer to a later block request is a 2.05 without Block2, the loop ends and that response is returned as it is: the blocks already joined are dropped and only its payload is written, with exit 0.
An error answer (4.xx) there is pinned as the response today (`ExecuteAsync_AnErrorInsteadOfTheNextBlock_IsTheResponse`), with exit 0 and only the error payload.

## Acceptance criteria

- [x] A test replays a success without Block2 in place of block 1 and the transfer ends non-zero, or writes a complete representation, as RFC 7959 allows.
- [x] The behaviour for an error answer in place of a later block is decided and recorded.
- [x] The library stays inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done in session lane 2. Cause: `CoapBlockwiseTransfer.ReceivePayloadAsync` gave any later answer without Block2 as the whole response. Both new plain-request tests failed against the old code (exit 0); the observation test hung there. Decision (success and error answers alike, exit 56, -f keeps 22) in ADR-1870. Coap unit tests 359 passed; Coap library 100% line and branch, 0 failing members.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 00a61d4d 6e7315c4 67b50437.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
