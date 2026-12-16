---
id: BL-6759
title: Make the Queued test stand-ins in FTP, IMAP and POP3 safe under parallel runs, as BL-6758 did for SMTP
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/Fakes/QueuedConnector.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/Fakes/QueuedListener.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/Fakes/QueuedTlsProvider.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/Fakes/QueuedConnector.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/Fakes/QueuedTlsProvider.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests/Fakes/QueuedConnector.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests/Fakes/QueuedTlsProvider.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6759 — Make the Queued test stand-ins in FTP, IMAP and POP3 safe under parallel runs, as BL-6758 did for SMTP

## Goal

The Queued test stand-ins of the FTP, IMAP and POP3 test projects hand each parallel run its own scripted connection, because each picks and records under a lock.

## Context

BL-6758 (commit 22bc722bda) fixed a flaky SMTP test: `QueuedConnector` and `QueuedTlsProvider` chose the scripted result with `Targets.Count - 1` or `Handshakes.Count - 1` right after an unsynchronised `List.Add`, so two parallel runs could get the same connection. The same pattern is in the FTP, IMAP and POP3 test projects' `Fakes` folders. The LDAP `Cgr234ConnectionTests` and PrivacyPass `PrivacyPassTransferHookTests` sequence connectors were checked: each test runs its handler once, sequentially, so they are left alone.

## Acceptance criteria

- [ ] FTP `QueuedConnector`, `QueuedListener` and `QueuedTlsProvider`, IMAP and POP3 `QueuedConnector` and `QueuedTlsProvider` take a `System.Threading.Lock` around add-and-index (and the events list), in the style of the SMTP fix.
- [ ] `dotnet build -warnaserror` of the three test projects is clean and each project is green with `TestCategory!=Integration`.
- [ ] Each project's parallel-session test passes 50 times in a row, with the command and result recorded in Notes.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 6acf2139 ce1a4090 4206e303.
