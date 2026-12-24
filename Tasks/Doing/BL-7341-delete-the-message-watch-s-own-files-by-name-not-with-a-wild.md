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
completed:
---
# BL-7341 — Delete the message watch's own files by name, not with a wildcard

## Goal

`sh Messages/messages.sh watch` deletes only files it names (Stewart's rule of 2026-12-24).

## Context

Asked for by Surl on 2026-12-24, which has made the same change (its BL-2985); the file is the same in every linked repository. In `watch()`,
`rm -f "$store"/watch-$$.*` becomes `rm -f "$store/watch-$$.sh" "$store/watch-$$.shown" "$store/watch-$$.new"`. Until then this repository's session runs `check` in a loop instead of `watch`.

## Acceptance criteria

- [ ] No `rm` in `Messages/messages.sh` uses a wildcard.
- [ ] In a throwaway repository a new watch clears its own three leftovers, leaves another watch's files alone, and still prints a waiting message.
- [ ] The file is byte for byte the one on Surl's main branch, or Notes says how it differs.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: a9abaf98 cb1f0446 0073e0f9.
