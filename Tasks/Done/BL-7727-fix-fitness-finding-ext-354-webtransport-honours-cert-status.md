---
id: BL-7727
title: Fix fitness finding EXT-354: webtransport honours --cert-status
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/WebTransport]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7727 — Fix fitness finding EXT-354: webtransport honours --cert-status

## Goal

webtransport exits 91 and sends no data when --cert-status is given and the server staples no good OCSP response.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T1739.md (commit f190f8370), reviewing v1.0.3 on Windows and Linux; it gives the repro, likely location and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [x] A focused unit test fails without the fix and passes with it.
- [x] The finding's acceptance check in the report is met.

## Notes

Cause: the handler's own QUIC handshake neither asked for a stapled OCSP response nor judged one, and on Windows the option was
dropped before it. `OwnHandshakeTerms` now carries the judge `--http3` uses, and `QuicHandshakeUnderTerms` asks and ends with exit 91
(ADR-2061). `dns://` with `--dns-transport quic` shares the code and is fixed with it. Commit "fix(quic): BL-7727".

Measured on Windows against a .NET `QuicListener` that staples nothing: exit 91 and no stream opened, as `--http3-only` gives 91.
A good staple is covered by unit tests only. `coaps` has the same gap (BL-7734).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53254674850 passed
