---
id: GF-0101
title: Upstream curl 8.23.0 changed protocols items
area: protocols
platform: windows
key: protocols:newest
severity: Low
status: open
scope: newest
introduced-in: 8.23.0
opened: 2026-12-02_1608
closed:
regression: false
items: [protocols:smb, protocols:smbs]
touches: []
task:
tasks: []
---
# GF-0101 - Upstream curl 8.23.0 changed protocols items

## Summary

Upstream curl 8.23.0 added, changed or removed protocols items since 8.22.0.

## Evidence

- protocols:smb: removed in 8.23.0.
- protocols:smbs: removed in 8.23.0.

## Suggestion

Bring these items to Curl when the target moves to 8.23.0.

## Measurements


## Log

- 2026-12-02_1608: Opened from the release diff 8.22.0 to 8.23.0.
