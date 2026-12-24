---
id: BL-7116
title: Add the missing final newline to Mqtt5RefusedPublishUploadSizeTests so dotnet format passes
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitTests/Client/Mqtt5RefusedPublishUploadSizeTests.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7116 — Add the missing final newline to Mqtt5RefusedPublishUploadSizeTests so dotnet format passes

## Goal

`dotnet format --verify-no-changes` is clean for the Mqtt5 unit tests.

## Context

Measured 2026-12-22: `dotnet format` on the Mqtt5 `.UnitTests` project reports FINALNEWLINE at line 65 of `Client/Mqtt5RefusedPublishUploadSizeTests.cs`.


## Acceptance criteria

- [ ] `dotnet format Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitTests --verify-no-changes` exits 0.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: dd56113e.
