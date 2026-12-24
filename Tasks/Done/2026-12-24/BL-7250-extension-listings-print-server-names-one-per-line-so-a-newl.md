---
id: BL-7250
title: Extension listings print server names one per line, so a newline in a name forges a line
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3, Extended/Protocols/AzureStorage, Extended/Protocols/GoogleCloudStorage, Extended/Protocols/OciRegistry, Extended/Features/WebDavTools, Extended/Abstractions, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7250 — Extension listings print server names one per line, so a newline in a name forges a line

## Goal

A server-supplied name cannot forge a line in an extension listing.

## Context

Related to BL-7228. Read in the code only, not measured: object keys, blob names and similar are printed one per line, so a newline inside a name looks like two entries. Decide the escaping in an ADR, since a script may read these names back.

## Acceptance criteria

- [x] A name containing CR or LF occupies exactly one line in each listing.
- [x] A focused unit test in each changed library's own `.UnitTests` project pins the behaviour.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Same fault, found in BL-7256 (read in the code, not measured): `--webdav-list` (`WebDavListTransferHook.LineOf`) and
`--webdav-sync` (`WebDavSyncTransferHook.WriteLineAsync`, the `refused` lines) write the percent-decoded href into their
output lines unescaped, so `%0A` or `%1B` in an href reaches the output as that byte. `Extended/Features/WebDavTools`
is added to `touches` for it.

Commit "fix(extended): BL-7250 ...", ADR-1887: `ServerTextEscaping.EscapeListedName` writes each control character as `\xHH` and a
backslash that reads as such an escape as `\x5C`, so a script can read every name back. Applied to the S3, Azure (blob and
Data Lake), Google Cloud Storage and `--webdav-list` listings and `--webdav-sync`'s `refused` lines. `--webdav-sync`'s
`current` and `downloaded` lines are local paths, whose names the planner already refuses with a control character. The
OCI extension writes no listing of its own (it writes the server's body), so it is unchanged. Not run against a live
server.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 9f1d288b 892cfaac c271975f.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
