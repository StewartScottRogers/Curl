---
id: BL-7397
title: Syslog: send syslog:// messages over UDP and TCP, registered
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-7396]
touches: [Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Client, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Transport, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/CLAUDE.md, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Internals.md, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Client, Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/Transport, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionCatalogue.cs, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionDescriptionCatalogue.cs, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionOptionCatalogue.cs, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionTransferHookCatalogue.cs, Documentation/Protocols.md, README.md, CommandLine/Cli/Curl.Cli.UnitLibrary/UploadUrl.cs, CommandLine/Cli/Curl.Cli.UnitTests/UploadUrlTests.cs, Hosts/Curl/Curl.Console.UnitTests/SyslogCommandLineTests.cs, Hosts/Mcp/Curl.Mcp.UnitLibrary/McpExtensionOptionPathTable.cs, Conformance/Extended/Curl.Conformance.Extended.UnitTests/CurlSurface/Transfer/Syslog, Documentation/Conformance/Extended/CurlSurface-Transfer.md, Documentation/Conformance/Extended/CurlSurface-Transfer-Syslog.md, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-25
completed: 2026-12-26
---
# BL-7397 — Syslog: send syslog:// messages over UDP and TCP, registered

## Goal

`curl -d hello syslog://host/` sends one message over UDP, or over TCP with `--syslog-transport tcp`, and `-T` sends one message for each line.

## Context

Part of the syslog client Surly asked for on 2026-12-25 and Stewart approved for Curl the same day. The spec, version 1, is shared with Surl's collector: https://github.com/StewartScottRogers/Surly/blob/7047e15b3979cc6e2471e53b26c2162e37a7a3f2/Documentation/Planning/Protocols-In-Work/Syslog.md. Version 2 changes nothing Curl does: https://github.com/StewartScottRogers/Surly/blob/d21a8c453/Documentation/Planning/Protocols-In-Work/Syslog.md. The standards win over it: RFC 5424 (message), 5426 (UDP), 6587 (TCP), 5425 (TLS). A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standards and the spec's tables, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.DnsQuery.UnitLibrary`, with `--dns-transport`, is the closest model. ADR numbers 1971 to 1973 are set aside for the syslog tasks: check that they are free.

Watch for this: curl adds the name of a `-T` file to a URL that ends in `/`, which would give a correct syslog URL a path. Check how the other extended protocols that take `-T` deal with it.

## Acceptance criteria

- [x] `--syslog-transport udp|tcp` chooses the carrier, `udp` by default, port 514; another value is exit 2.
- [x] Over TCP every message is framed by octet counting, S1 and S5 exactly as the spec shows, all over one connection, which Curl then closes.
- [x] `-T file syslog://host/` works with and without a query, and `-T -` reads stdin.
- [x] Neither `-d` nor `-T` is exit 2, `-u` is exit 4, host not found 6, TCP refused 7 (case C3), a datagram too large or a failed send 55, and `--ssl-reqd` with `syslog://` 64; each has a test.
- [x] A user name or password in the URL is refused with exit 4, as `-u` is, and a `-T` file with no line that has text sends nothing and gives exit 0; both are in the ADR.
- [x] Nothing is written to stdout, and the help and `--ai-help` say that exit 0 means sent, not received, and that a UDP message can be lost unnoticed.
- [x] `curl --extensions` lists the extension, and with `CURL_EXTENSIONS=0` the URL fails as an unsupported scheme does.
- [x] `Documentation/Protocols.md` and the Protocols section of `README.md` name the scheme.
- [x] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- `curl --extensions` in the criteria is now `curl --extended-help` (renamed by BL-4459); it and `--ai-help extensions` list `syslog`.
- ADR-1972. The built curl sent S1-S6 byte for byte over UDP and TCP to a loopback receiver, and C1-C3 gave exits 3, 3 and 7.
- Gates: Syslog, Cli, Composition and Mcp libraries have no failing member.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 4fd82159 053045c9 49698f3b 44fa3c46 42812898 e5d130e8 4a75e8cc 688d38f7 162f8b9f 5b435bc9.
- 2026-12-26: Doing -> Done. CI run 52028416116 passed
