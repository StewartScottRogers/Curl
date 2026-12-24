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
completed: 2026-12-24
---
# BL-7313 — Give -R its file time on oci:// downloads, or refuse it

## Goal

`curl -R` on an `oci://` download keeps the object's `Last-Modified` time, or exits 4.

## Context

BL-7206 (ADR-1900) made `s3://`, `gs://` and Azure downloads honour `-R`; `oci://` was not named by a finding and was left alone. Read in the code, not reproduced. ADR-1557: an option a scheme cannot honour is refused.

## Acceptance criteria

- [x] `-R` on an `oci://` download is honoured or refused with exit 4.
- [x] A focused unit test in the OciRegistry `.UnitTests` project pins it.

## Notes

- 2026-12-24 (session lane 7): `-R` is honoured, not refused (ADR-1910), in commit eb9b0b498a. Confirmed by
  `FitnessRemoteTimeTests` against a scripted registry; not run against a real registry. OciRegistry tests 288 passed,
  both quality measures 100%, 0 failing. `dotnet format --verify-no-changes` on the test project reports one import
  order complaint in the untouched `FitnessExt164Tests.cs`.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 627c4895 f95de570.
- 2026-12-24: Doing -> Done. CI run 51589185570 passed
