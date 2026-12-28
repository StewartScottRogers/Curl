---
id: BL-7398
title: Syslog: send syslogs:// messages over TLS
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-7397]
touches: [Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Client, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Transport/Tls, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Transport/Tls, Documentation/Protocols.md, README.md, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Transport, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Internals.md, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Client, Hosts/Curl/Curl.Console.UnitTests/SyslogsCommandLineTests.cs, Conformance/Extended/Curl.Conformance.Extended.UnitTests/CurlSurface/Transfer/Syslog, Documentation/Conformance/Extended/CurlSurface-Transfer.md, Documentation/Conformance/Extended/CurlSurface-Transfer-Syslog.md, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-25
completed: 2026-12-26
---
# BL-7398 — Syslog: send syslogs:// messages over TLS

## Goal

`curl -d hello syslogs://host/` sends the same framed messages over TLS, on port 6514.

## Context

Part of the syslog client Surly asked for on 2026-12-25 and Stewart approved for Curl the same day. The spec, version 1, is shared with Surl's collector: https://github.com/StewartScottRogers/Surly/blob/7047e15b3979cc6e2471e53b26c2162e37a7a3f2/Documentation/Planning/Protocols-In-Work/Syslog.md. Version 2 changes nothing Curl does: https://github.com/StewartScottRogers/Surly/blob/d21a8c453/Documentation/Planning/Protocols-In-Work/Syslog.md. The standards win over it: RFC 5424 (message), 5426 (UDP), 6587 (TCP), 5425 (TLS). A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standards and the spec's tables, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.DnsQuery.UnitLibrary`, with `--dns-transport`, is the closest model. ADR numbers 1971 to 1973 are set aside for the syslog tasks: check that they are free.

RFC 5425. The TLS options (`-k`, `--cacert`, `--cert`, `--key`) come from the shared TLS provider, as for `dns://` over TLS.

## Acceptance criteria

- [x] `syslogs://` uses TLS on port 6514 by default, and `--syslog-transport` does not change it.
- [x] `close_notify` is sent after the last message and before the connection closes; a test proves the order.
- [x] A certificate that is not trusted is exit 60 with nothing sent (case C4); `-k` and `--cacert` make it work, and a client certificate is presented when the server asks for one.
- [x] Cases S1 to S6 give the same bytes inside TLS as over TCP.
- [x] Help, `--ai-help`, `Documentation/Protocols.md` and `README.md` name `syslogs`.
- [x] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- ADR-1973. The built curl sent S1-S6 to a loopback TLS receiver with the TCP bytes, under TLS 1.3 and 1.2; each stream ended cleanly after close_notify, and C4 gave exit 60 with nothing sent.
- On Windows a PEM --cert/--key is exit 58, as with Schannel curl; a PKCS#12 client certificate is presented. PEM --cert/--key is tested off Windows.
- Gates: the Syslog library has no failing member.

- CI (run 52032160153, Linux) failed the untrusted-certificate test, which was wrong, not the code: the type-23 record was curl's encrypted TLS 1.3 alert (19 bytes; the server read it as "alert unknown ca"). The test now checks TLS 1.2 and TLS 1.3 separately. The class and the Syslog unit tests pass in Ubuntu WSL.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 9a3da5fb 921f6a2f 74f8f332 9acd59e5 b1823af2 162f8b9f 5b435bc9.
- 2026-12-26: Doing -> Done. CI run 52033612409 passed
