---
id: BL-7341
title: Delete the message watch's own files by name, not with a wildcard
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Messages/messages.sh]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7341 — Delete the message watch's own files by name, not with a wildcard

## Goal

`sh Messages/messages.sh watch` deletes only files it names (Stewart's rule of 2026-12-24).

## Context

Asked for by Surl on 2026-12-24, which has made the same change (its BL-2985); the file is the same in every linked repository. In `watch()`,
`rm -f "$store"/watch-$$.*` becomes `rm -f "$store/watch-$$.sh" "$store/watch-$$.shown" "$store/watch-$$.new"`. Until then this repository's session runs `check` in a loop instead of `watch`.

## Acceptance criteria

- [x] No `rm` in `Messages/messages.sh` uses a wildcard.
- [x] In a throwaway repository a new watch clears its own three leftovers, leaves another watch's files alone, and still prints a waiting message.
- [x] The file is byte for byte the one on Surl's main branch, or Notes says how it differs.

## Notes

- 2026-12-24 (session lane 7): the watch's first `rm` used `watch-$$.*`; it now names `.sh`, `.shown` and `.new`, the only three the script makes. `Messages/messages.sh` is byte for byte Surl's main (blob efc731e7a3). Tried in two throwaway repositories on this computer: the three leftovers carrying the new watch's id were cleared or replaced, a `.keep` file and another watch's three files stayed, the waiting message was printed, and the watch's own two files were gone when it ended. No ADR.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: a9abaf98 cb1f0446 0073e0f9.
- 2026-12-24: Doing -> Done. CI run 51658024460 passed
