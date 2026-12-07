---
id: BL-6426
title: Fix the ADR links broken by renumbering in the decisions README, ADR-0818 and ADR-0916
priority: Low
assignee: Claude
pipeline: docs
depends-on: []
touches: [Documentation/Planning/Decisions/README.md, Documentation/Planning/Decisions/ADR-0818*, Documentation/Planning/Decisions/ADR-0916*]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6426 — Fix the ADR links broken by renumbering in the decisions README, ADR-0818 and ADR-0916

## Goal

Every relative Markdown link under `Documentation/Planning/Decisions/` resolves to an existing file.

## Context

Found on 2026-12-05 by BL-6410 (fitness finding EXT-144, commit cbc5bd2df8). Those links broke when ADR files were renumbered after lanes clashed on numbers, not in the ADR-1540 folder move. BL-6410 fixed the move's broken links in `Documentation/Protocols.md` and the root `README.md` and left these. Start with a PowerShell loop over every `](...)` target in each `.md` file of the folder, resolving it relative to the file's own directory. For each broken link, find the renamed ADR by its title or slug (`git log --follow --diff-filter=R`) and point the link at it. Don't renumber any ADR.

## Acceptance criteria

- [x] The link-check loop over `Documentation/Planning/Decisions/*.md` prints 0 broken links. The loop and its output are recorded in the Log.
- [x] Every link fixed points to the ADR the text names, checked by title.

## Notes

Fixed 15 stale README links (renumbered ADR files, matched by exact slug, each slug unique), ADR-0916's ADR-0909 link (now ADR-0910, same title), and ADR-0818's illustrative `ADR-0900-...` link, now plain code text. README row labels were left as they are; no ADR renumbered.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 8269ee55 f4ae9698.
- 2026-12-05: Link check (PowerShell loop over every `](target)` in Decisions/*.md, resolved from the file's own directory, Test-Path) listed 18 broken links before and printed 0 after.
- 2026-12-05: Doing -> Done. ADR links in the decisions README, ADR-0818 and ADR-0916 resolve; link check prints 0 broken
