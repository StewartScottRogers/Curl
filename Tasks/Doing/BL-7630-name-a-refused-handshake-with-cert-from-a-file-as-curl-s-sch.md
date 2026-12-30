---
id: BL-7630
title: Name a refused handshake with --cert from a file as curl's Schannel build does over TLS 1.2
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-29
completed:
---
# BL-7630 — Name a refused handshake with --cert from a file as curl's Schannel build does over TLS 1.2

## Goal

With `--cert` from a file over TLS 1.2, Curl on Windows gives curl 8.24.0's exit code and text for a refused handshake.

## Context

Left over from BL-7607 (its Notes). Read from the code and the BL-7607 work: the hand-built client names the alert's own status where curl says `SEC_E_DECRYPT_FAILURE`, and has no rule for a failed send (exit 55). Measure again before changing it. See ADR-1558.

## Acceptance criteria

- [ ] The case is measured with curl 8.24.0's Schannel build, closing and resetting servers, at least 20 runs each.
- [ ] Curl gives the answer curl gives in most runs, or ADR-1558 names why it cannot.
- [ ] Unit tests pin each rule, and the changed libraries stay inside the four quality gates.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 66ee4136 3f2ff4aa e5413fb2.
