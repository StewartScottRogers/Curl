---
id: BL-7458
title: Write the CONNECT reply head to -D for IMAP, POP3, SMTP, FTP and LDAP StartTLS
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ConnectionOpenedCapturingTransferEvents.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/IConnectReplyHeadWritingEvents.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/IConnectReplyHeadWritingEventsTests.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpDataConnectEvents.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/Bl7458ConnectReplyHeadTests.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/Bl7458ConnectReplyHeadTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/IConnectReplyHeadWritingEvents.cs, Transfer/Networking/Curl.Networking.UnitLibrary/RedialedConnectTransferEvents.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Internals.md]
requirement: none
created: 2026-12-27
completed: 2026-12-27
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

- [x] With an HTTP and an HTTPS proxy, `-D` writes the same CONNECT reply head as curl 8.24.0 for `imap`, `pop3`, `smtp` and `ftp`.
- [x] LDAP StartTLS through a proxy tunnel is measured against curl 8.24.0 and matches it.
- [x] A focused unit test shows that wrapped events still receive the CONNECT reply head.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Done in 09c62ffede, session lane 6, 2026-12-27.
- Cause, in one shared place: the events these handlers wrap for a connect did not implement `IConnectReplyHeadWritingEvents`, so the
  connector had nowhere to write the head. The interface moved to `Curl.Protocol.Abstractions`, and
  `ConnectionOpenedCapturingTransferEvents` and FTP's `FtpDataConnectEvents` pass each head on. For FTP curl also writes the head of
  the data connection's CONNECT; Curl does now.
- LDAP StartTLS was affected too, since BL-7041; plain LDAP was right.
- Measured on Linux against curl 8.24.0 (two builds, one with LDAP) through an HTTP and an HTTPS proxy, with accepted, refused (403) and
  407-then-200 replies and with STARTTLS: 66 of 68 `-D` files are equal. The other two are FTP after a 407: Curl asks for the data
  connection's tunnel without credentials again and gets a second 407. That was so before; a new task covers it.
- `-i`, `-v`, `%{http_connect}` and `%header{}` print the same as before the change in every case.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 41cd3b83 3ac641fe 36887931 722cb6df c271975f efc6e1b7.
- 2026-12-27: Doing -> Done. CI run 52159915533 passed
