---
id: BL-6254
title: Close GF-0101: Upstream curl 8.23.0 changed protocols items
priority: Low
assignee: Claude
pipeline: protocol
depends-on: []
touches: []
requirement: none
created: 2026-12-02
completed:
---
# BL-6254 — Close GF-0101: Upstream curl 8.23.0 changed protocols items

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0101 (Upstream curl 8.23.0 changed protocols items), so a later gap analysis measures each of `protocols:smb`, `protocols:smbs` as `match`.

## Context

- Finding: GF-0101, filed by the gap analysis office (ADR-0433).
- Area: protocols. Severity: Low. Introduced in: 8.23.0.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `protocols:smb`, `protocols:smbs`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/_PROTOCOLS.md` in the curl 8.23.0 release tarball.
- Touches: none. The finding named no Curl project outside the office, so this task has no touches and runs alone.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

- protocols:smb: removed in 8.23.0.

- protocols:smbs: removed in 8.23.0.

Suggestion, copied from the finding:

Bring these items to Curl when the target moves to 8.23.0.

## Acceptance criteria

- [ ] `protocols:smb`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [ ] `protocols:smbs`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-02: Created.
