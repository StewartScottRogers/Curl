---
id: BL-6200
title: Fix IMAP command order to match curl 8.23.0 (upstream 804)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6191]
touches: [Curl.Original.Protocol.Imap.UnitLibrary, Curl.Original.Protocol.Imap.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-02
completed:
---
# BL-6200 — Fix IMAP command order to match curl 8.23.0 (upstream 804)

## Goal

Curl's IMAP client sends what curl 8.23.0 sends, and upstream case 804 passes again.

## Context

BL-6191 re-vendored the upstream test data at `curl-8_23_0` and took upstream cases 804 off `PassingUpstreamCases.txt` because their expectations changed in 8.23.0. test804 expects ``A005 SELECT private`` where Curl sends ``A005 FETCH 456 BODY[2.3]``. Measure real curl 8.23.0 with `Record-CurlExchange.ps1` before pinning output; the touches are a best guess from the symptom, widen them as the lane rules allow.

## Acceptance criteria

- [ ] Upstream cases 804 pass and are back on `PassingUpstreamCases.txt`.
- [ ] Each fix has a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- [ ] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 1ad480f6 02de8c5f 44447f62.
