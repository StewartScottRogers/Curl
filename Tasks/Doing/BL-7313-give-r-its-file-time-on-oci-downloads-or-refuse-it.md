---
id: BL-7313
title: Give -R its file time on oci:// downloads, or refuse it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/OciRegistry]
requirement: none
created: 2026-12-24
completed:
---
# BL-7313 — Give -R its file time on oci:// downloads, or refuse it

## Goal

`curl -R` on an `oci://` download keeps the object's `Last-Modified` time, or exits 4.

## Context

BL-7206 (ADR-1900) made `s3://`, `gs://` and Azure downloads honour `-R`; `oci://` was not named by a finding and was left alone. Read in the code, not reproduced. ADR-1557: an option a scheme cannot honour is refused.

## Acceptance criteria

- [ ] `-R` on an `oci://` download is honoured or refused with exit 4.
- [ ] A focused unit test in the OciRegistry `.UnitTests` project pins it.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 627c4895 f95de570.
