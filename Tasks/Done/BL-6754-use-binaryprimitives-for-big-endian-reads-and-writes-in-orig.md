---
id: BL-6754
title: Use BinaryPrimitives for big-endian reads and writes in original protocols and extensions
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/TelnetTraceReporter.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspInterleavedFrameFilter.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapBerWriter.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs, Extended/Features/Dane/Curl.Extension.Dane.UnitLibrary/Dnssec/DnssecSignatureAlgorithm.cs, Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/Session/WebSocketReplSession.cs, Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitLibrary/IpStack/InternetChecksum.cs, Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitLibrary/Encoding/Mqtt5Writer.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6754 — Use BinaryPrimitives for big-endian reads and writes in original protocols and extensions

## Goal

Big-endian reads and writes in the Telnet, Rtsp and Ldap original protocols and the Coap, Dane, WebSocketRepl, WireGuard and Mqtt5 extensions use BinaryPrimitives.

## Context

ADR-1639. Sites: TelnetTraceReporter.cs, RtspInterleavedFrameFilter.cs, LdapBerWriter.cs, CoapProtocolHandler.cs (Client/), DnssecSignatureAlgorithm.cs (Dnssec/), WebSocketReplSession.cs (Session/), InternetChecksum.cs (IpStack/, the Internet checksum itself stays hand-built; only 16-bit word reads change) and Mqtt5Writer.cs (Encoding/). Mqtt5 variable-byte integers, BER lengths and 24-bit values have no BCL API and stay hand-built.

Verify every site with a fresh grep first: the survey that found these sampled, so more sites may exist in the named files, and a named site may already be gone. Keep output bytes and behaviour identical, including error text and exit codes. Keep the four quality gates (100% line and branch coverage, complexity at most 10, CRAP at most 30) on every library touched, and keep or add unit tests in the library's own .UnitTests project (test files may be added there). No new package; the BCL is part of the SDK. ADR-1639 tier 1: universal primitives call the BCL unless a reason is stated.

## Acceptance criteria

- [x] Each named file uses BinaryPrimitives for 16 and 32-bit big-endian values; hand-built varints, BER lengths and 24-bit lengths stay and each is noted in a comment.
- [x] Existing tests pass unchanged; bytes on the wire are identical.
- [x] dotnet build of the eight touched libraries with -warnaserror is clean and their fast tests pass.
- [x] Measure-CodeQuality.ps1 on the eight libraries shows all four gates met.
- [x] No extension gains a reference to an original protocol library or another extension (VerifyExtensionIsolation stays green).

## Notes

BCL survey: BinaryPrimitives (ReadUInt16BigEndian, WriteUInt16/Int32/UInt32BigEndian). Hand-built and kept, each noted in a comment: Mqtt5 variable byte integers, LDAP shortest-form BER lengths. Fresh grep found no further sites in the named files; Mqtt5Reader (not named) left alone. If a lane finds the eight libraries too many for one run, split by library as new tasks.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: cff3b66b bdb63a3e 5ec5928a acab6804 ac217449.
- 2026-12-16: Doing -> Done. Eight libraries use BinaryPrimitives; builds clean, fast tests pass, gates met
