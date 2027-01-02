---
id: BL-7718
title: Make the repository's Claude Code hooks meet the compatibility standard
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [.claude/hooks, .claude/settings.json]
lane: no
requirement: none
created: 2027-01-01
completed:
---
# BL-7718 — Make the repository's Claude Code hooks meet the compatibility standard

## Goal

No hook of this repository can stop Claude Code: each has a time limit and fails politely, and the audit guard blocks only the action it protects.

## Context

Standards/Compatibility.md in the ohreallymedia repository (commit 4c9629c), approved by Stewart on 2027-01-01: "approve the compatibility standard". Do not change the start scripts: holding back host updates is to be built once and shared.

## Acceptance criteria

- [ ] Each hook in .claude/settings.json has a time limit and, when it cannot run, says which tool is off line, why and how to turn it off.
- [ ] A test injects a missing shell, a crash and a hang into each hook and the host carries on.

## Notes

- 2027-01-01 (broadcast from ohreallymedia): point 3 of its Standards/Compatibility.md now names the off switch: `%LOCALAPPDATA%\darkfactory\tools-off` (without LOCALAPPDATA, `~/.local/share/darkfactory/tools-off`). Every tool of ours reads it.

## Log

- 2027-01-01: Created.
