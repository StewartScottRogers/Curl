---
id: BL-7365
title: Write no using HTTP/2 line for a DoH exchange, as curl 8.24.0 writes none
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-24
completed:
---
# BL-7365 — Write no using HTTP/2 line for a DoH exchange, as curl 8.24.0 writes none

## Goal

A DoH request's -v lines hold no using HTTP/ line curl 8.24.0 does not write.

## Context

BL-7335 (ADR-1938) measured curl 8.24.0 on Windows: no using HTTP/2 or HTTP/3 line for a transfer. DohDnsResolver.Exchange.cs still writes using HTTP/2 in two places; measure a DoH request over h2 with curl 8.24.0 first.

## Acceptance criteria

- [ ] Notes hold curl 8.24.0's -v lines for a DoH request over HTTP/2, Curl's match them, and a unit test pins it, inside the quality gates.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 81038e77.
