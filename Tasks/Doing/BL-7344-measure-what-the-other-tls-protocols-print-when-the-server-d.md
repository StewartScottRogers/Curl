---
id: BL-7344
title: Measure what the other TLS protocols print when the server drops the connection without close_notify
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSessionMessages.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3SessionMessages.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspIoFailures.cs, Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitLibrary/DictIoFailures.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapSearch.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7344 — Measure what the other TLS protocols print when the server drops the connection without close_notify

## Goal

IMAP, POP3, RTSP, DICT and LDAP over TLS, or a TLS proxy, print what the platform's curl 8.24.0 prints when the server drops the connection without `close_notify`.

## Context

Found in BL-7271, by reading only: FTP, HTTP, Gopher, MQTT and WebSocket handle `MissingCloseNotifyException`; these five libraries never name it and have the general
"Failure when receiving data from the peer" for exit 56. Nothing was measured, so there may be no difference: curl may end some of these with another exit code.
BL-7271's Notes hold the messages of each curl build for FTPS.

## Acceptance criteria

- [ ] Notes state what curl 8.24.0 prints and its exit code for each of the five, measured, and Curl does the same per platform, each difference pinned by a test.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: b388610c c271975f.
