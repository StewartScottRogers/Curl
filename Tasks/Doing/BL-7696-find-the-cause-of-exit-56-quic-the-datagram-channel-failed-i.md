---
id: BL-7696
title: Find the cause of exit 56 "QUIC: the datagram channel failed" in a MASQUE connect-ip run
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Quic]
requirement: none
created: 2027-01-01
completed:
---
# BL-7696 — Find the cause of exit 56 "QUIC: the datagram channel failed" in a MASQUE connect-ip run

## Goal

A MASQUE connect-ip transfer through an HTTP/3 proxy does not fail with exit 56 on a healthy loopback.

## Context

Reported by the Surly Cookbook Author on 2027-01-01 (message 20270101T074450Z), from Surly Documentation/Working/Flaky-Recipes.md. Recipe masque-run-http3-through-a-masque-proxy-from-an-agent, Windows, Surly CI run 52961194650, case connect-ip: exit 56 'QUIC: the datagram channel failed', seen once. BL-7689 to BL-7693 changed this area after v1.0.2.

## Acceptance criteria

- [ ] The Notes say which code reports the message and what could make it fail there.
- [ ] A unit test fails without the fix and passes with it, or the Notes say why no defect in Curl was found.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 53c1f109 b37c5107.
