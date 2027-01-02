---
id: BL-7715
title: Fix fitness finding EXT-349: coaps sends --cert or fails when it cannot
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Coap]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7715 — Fix fitness finding EXT-349: coaps sends --cert or fails when it cannot

## Goal

coaps never ignores --cert, and a missing certificate file fails the transfer.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0811.md (commit c5ee4330f), reviewing v1.0.2, Windows only; it gives the repro and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [x] A focused unit test fails without the fix and passes with it.
- [x] The finding's acceptance check in the report is met.

## Notes

Commits 0c0209a6b4 and 413054f162, ADR-2054. Cause: the handshake had no client certificate at all, and failed when a server asked for one. It now sends the `--cert` chain and a CertificateVerify, or fails with exit 58. Measured on Windows against libcoap 4.3.4a: `--cert nosuch.pem` exit 58 with nothing on stdout; a server that demands a certificate refuses without one (exit 35) and serves the resource with a P12 one. `CoapsTlsOptionsTests`, which fail with the fix switched off.

GitHub run 53202877275 on the same code: tests passed on Windows, Linux and macOS and all four gates passed; its macOS audit self-tests and Curl.Mcp pack were still queued.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53230970622 passed
