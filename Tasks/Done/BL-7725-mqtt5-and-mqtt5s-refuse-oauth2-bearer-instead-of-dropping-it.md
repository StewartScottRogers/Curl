---
id: BL-7725
title: mqtt5 and mqtt5s refuse --oauth2-bearer instead of dropping it
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitLibrary/Mqtt5SchemeHandler.cs]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7725 — mqtt5 and mqtt5s refuse --oauth2-bearer instead of dropping it

## Goal

`--oauth2-bearer` on `mqtt5://` and `mqtt5s://` is exit 4 before anything is connected, while `mqtt5+ws://` still sends it.

## Context

Found while fixing BL-7722 (ADR-2058). `Mqtt5SchemeHandler` declares one set of request options for its three schemes, and only `Mqtt5WebSocketUpgrade` reads the token. Read from the code, not measured.

## Acceptance criteria

- [x] `--oauth2-bearer` on `mqtt5` and `mqtt5s` is exit 4 and opens no connection.
- [x] `mqtt5+ws` still sends `Authorization: Bearer`.
- [x] Focused unit tests pin both.

## Notes

`Mqtt5SchemeHandler` refuses the token itself for `mqtt5` and `mqtt5s`, since a handler declares one answer for its schemes (ADR-2058,
amended). Commit "fix(mqtt5): BL-7725". Measured: exit 4 for both with no connection; `mqtt5+ws` sent `Authorization: Bearer tok`.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 7eef3e57 7a26fd76 4dcb4cdd.
- 2027-01-01: Doing -> Done. CI run 53254674850 passed
