---
id: BL-7261
title: Fail a CoAP block-wise download whose later answer is an error that carries Block2 instead of joining it as a block
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Blockwise/CoapBlockwiseTransfer.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitTests/Blockwise]
requirement: none
created: 2026-12-23
completed:
---
# BL-7261 — Fail a CoAP block-wise download whose later answer is an error that carries Block2 instead of joining it as a block

## Goal

A CoAP Block2 download never takes the payload of a 4.xx or 5.xx answer as part of the representation.

## Context

Found while working BL-7233; read in the code, not measured. `CoapBlockwiseTransfer.ReceivePayloadAsync` appends the payload of any later answer that carries Block2, whatever its response code, unless the ETag check refuses it. ADR-1870 covers only an answer without Block2.

## Acceptance criteria

- [ ] A test replays a 4.04 with Block2 in place of block 1 and the transfer ends non-zero without joining its payload to block 0.
- [ ] The library stays inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5f89d7d4 67b50437.
