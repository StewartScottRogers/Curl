---
id: BL-6415
title: webdav-sync reports an unchanged file current on the second run when a sibling name was refused
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitLibrary/Sync]
requirement: none
created: 2026-12-04
completed:
---
# BL-6415 — webdav-sync reports an unchanged file current on the second run when a sibling name was refused

## Goal

A second `--webdav-sync` of an unchanged collection prints `current` for every file it downloaded the first time, including when a sibling name was refused.

## Context

Seen while verifying BL-6383 (fitness finding EXT-148, commit 60178437ba). A loopback PROPFIND mock listed `/c/x.txt`, `/c/x.txt.` and `/c/y.txt%20`. The first `curl --webdav-sync c http://127.0.0.1:P/c/` printed `downloaded c\x.txt` and refused the other two, as intended. A second run printed `downloaded c\x.txt` again instead of `current`, with nothing changed on the server. It is not yet known whether the refused siblings cause this or whether any re-run does, for example a `getlastmodified` and local-timestamp comparison, or a size check. Start in `Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitLibrary/Sync/WebDavSyncPlanner.cs` and the code that sets the local file's time after a download.

## Acceptance criteria

- [ ] A unit test in `Curl.Extension.WebDavTools.UnitTests` plans a second sync of an unchanged listing (with and without a refused sibling) and gets `current` for the file downloaded before.
- [ ] The repro above, against a PowerShell loopback mock and a built `Curl.Console`, prints `current c\x.txt` on the second run (recorded in the Log).
- [ ] `Measure-CodeQuality.ps1 -Library Curl.Extension.WebDavTools.UnitLibrary` reports 0 failing members.

## Notes

## Log

- 2026-12-04: Created.
