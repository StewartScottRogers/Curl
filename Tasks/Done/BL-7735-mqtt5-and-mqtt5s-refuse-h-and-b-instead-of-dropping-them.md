---
id: BL-7735
title: mqtt5 and mqtt5s refuse -H and -b instead of dropping them
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitLibrary/Mqtt5SchemeHandler.cs]
requirement: none
created: 2027-01-01
completed: 2027-01-02
---
# BL-7735 — mqtt5 and mqtt5s refuse -H and -b instead of dropping them

## Goal

`-H` and `-b` on `mqtt5://` and `mqtt5s://` are exit 4 before anything is connected, while `mqtt5+ws://` still sends them.

## Context

Found while fixing BL-7725. Read from the code, not measured: only `Mqtt5WebSocketUpgrade` reads headers and cookies. `Mqtt5SchemeHandler` already refuses `--oauth2-bearer` this way.

## Acceptance criteria

- [x] `-H` and `-b` on `mqtt5` and `mqtt5s` are exit 4 and open no connection.
- [x] `mqtt5+ws` still sends both.
- [x] Focused unit tests pin both.

## Notes

Commit b0b492b5bf. Cause: the scheme handler declared Header and Cookie for all three schemes. `mqtt5` and `mqtt5s` now refuse both with exit 4 (ADR-2058, amended). Tests in `Mqtt5BearerTokenTests`.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: c2339da9 9d3735de 4dcb4cdd.
- 2027-01-02: Doing -> Done. CI run 53285970645 passed
