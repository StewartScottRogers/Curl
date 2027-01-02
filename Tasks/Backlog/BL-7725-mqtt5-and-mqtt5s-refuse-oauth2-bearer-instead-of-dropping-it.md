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
completed:
---
# BL-7725 — mqtt5 and mqtt5s refuse --oauth2-bearer instead of dropping it

## Goal

`--oauth2-bearer` on `mqtt5://` and `mqtt5s://` is exit 4 before anything is connected, while `mqtt5+ws://` still sends it.

## Context

Found while fixing BL-7722 (ADR-2058). `Mqtt5SchemeHandler` declares one set of request options for its three schemes, and only `Mqtt5WebSocketUpgrade` reads the token. Read from the code, not measured.

## Acceptance criteria

- [ ] `--oauth2-bearer` on `mqtt5` and `mqtt5s` is exit 4 and opens no connection.
- [ ] `mqtt5+ws` still sends `Authorization: Bearer`.
- [ ] Focused unit tests pin both.

## Notes

## Log

- 2027-01-01: Created.
