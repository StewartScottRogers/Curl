---
id: BL-7458
title: Write the CONNECT reply head to -D for IMAP, POP3, SMTP, FTP and LDAP StartTLS
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ConnectionOpenedCapturingTransferEvents.cs, Transfer/Networking/Curl.Networking.UnitLibrary/IConnectReplyHeadWritingEvents.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyConnect.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7458 — Write the CONNECT reply head to -D for IMAP, POP3, SMTP, FTP and LDAP StartTLS

## Goal

`-D file` holds the proxy's CONNECT reply head for a tunnelled IMAP, POP3, SMTP or FTP transfer, as curl 8.24.0 writes it.

## Context

Found by session lane 6 on 2026-12-27 beside BL-7041. With `-p -x http://127.0.0.1:P -D file` (an HTTP or an HTTPS proxy), curl 8.24.0
writes the CONNECT reply head to the file for `imap`, `pop3`, `smtp` and `ftp`; Curl writes nothing. `https` is right.

Cause: `TcpConnector.ProxyConnect.cs` writes the head only when `target.Events` is an `IConnectReplyHeadWritingEvents`. These
handlers wrap their events in `ConnectionOpenedCapturingTransferEvents`, which does not pass that interface on. LDAP with StartTLS uses
the same wrapper since BL-7041, so it is probably affected as well: measure curl there first, nobody has.

## Acceptance criteria

- [ ] With an HTTP and an HTTPS proxy, `-D` writes the same CONNECT reply head as curl 8.24.0 for `imap`, `pop3`, `smtp` and `ftp`.
- [ ] LDAP StartTLS through a proxy tunnel is measured against curl 8.24.0 and matches it.
- [ ] A focused unit test shows that wrapped events still receive the CONNECT reply head.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 41cd3b83 3ac641fe 36887931 722cb6df c271975f efc6e1b7.
