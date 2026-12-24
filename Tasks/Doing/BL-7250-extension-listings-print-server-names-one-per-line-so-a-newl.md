---
id: BL-7250
title: Extension listings print server names one per line, so a newline in a name forges a line
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3, Extended/Protocols/AzureStorage, Extended/Protocols/GoogleCloudStorage, Extended/Protocols/OciRegistry, Extended/Features/WebDavTools]
requirement: none
created: 2026-12-23
completed:
---
# BL-7250 — Extension listings print server names one per line, so a newline in a name forges a line

## Goal

A server-supplied name cannot forge a line in an extension listing.

## Context

Related to BL-7228. Read in the code only, not measured: object keys, blob names and similar are printed one per line, so a newline inside a name looks like two entries. Decide the escaping in an ADR, since a script may read these names back.

## Acceptance criteria

- [ ] A name containing CR or LF occupies exactly one line in each listing.
- [ ] A focused unit test in each changed library's own `.UnitTests` project pins the behaviour.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Same fault, found in BL-7256 (read in the code, not measured): `--webdav-list` (`WebDavListTransferHook.LineOf`) and
`--webdav-sync` (`WebDavSyncTransferHook.WriteLineAsync`, the `refused` lines) write the percent-decoded href into their
output lines unescaped, so `%0A` or `%1B` in an href reaches the output as that byte. `Extended/Features/WebDavTools`
is added to `touches` for it.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 9f1d288b 892cfaac c271975f.
