---
id: BL-7714
title: Fix fitness finding EXT-348: coaps honours --tls-max, --tlsv1.3 and --ciphers or refuses them
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Coap]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7714 — Fix fitness finding EXT-348: coaps honours --tls-max, --tlsv1.3 and --ciphers or refuses them

## Goal

coaps does not connect in a way the TLS version or cipher options forbid.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0811.md (commit c5ee4330f), reviewing v1.0.2, Windows only; it gives the repro and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [x] A focused unit test fails without the fix and passes with it.
- [x] The finding's acceptance check in the report is met.

## Notes

Commit 0c0209a6b4, ADR-2054. Cause: the DTLS handshake read no TLS option but the trust settings. `ITlsProvider.TermsOfOwnTls12Handshake` now gives it the suites allowed, or the refusal. Measured on Windows against libcoap 4.3.4a: `--tls-max 1.1` and `--tlsv1.3` exit 35, `--ciphers NOPE` exit 59, all with nothing on stdout; `--tlsv1.2` exit 0. `CoapsTlsOptionsTests` and `OwnTls12HandshakeTermsTests`; the former fail with the fix switched off. Left over: BL-7723, BL-7721.

GitHub run 53202877275 on the same code: tests passed on Windows, Linux and macOS and all four gates passed; its macOS audit self-tests and Curl.Mcp pack were still queued.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53230970622 passed
