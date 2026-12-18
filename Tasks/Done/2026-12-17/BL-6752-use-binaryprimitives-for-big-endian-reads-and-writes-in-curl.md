---
id: BL-6752
title: Use BinaryPrimitives for big-endian reads and writes in Curl.Networking
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/Socks4Handshake.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Socks5Handshake.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Socks5GssapiNegotiation.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SessionTicketRecordDetector.cs, Transfer/Networking/Curl.Networking.UnitLibrary/DnsQueryEncoder.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsSessionPacking.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6752 — Use BinaryPrimitives for big-endian reads and writes in Curl.Networking

## Goal

Big-endian 16 and 32-bit reads and writes in Curl.Networking use System.Buffers.Binary.BinaryPrimitives instead of shift-and-mask code.

## Context

ADR-1639. Sites in Transfer/Networking/Curl.Networking.UnitLibrary: Socks4Handshake.cs, Socks5Handshake.cs, Socks5GssapiNegotiation.cs, SessionTicketRecordDetector.cs, DnsQueryEncoder.cs, TlsSessionPacking.cs. 24-bit lengths and varints have no BCL API and stay hand-built.

Verify every site with a fresh grep first: the survey that found these sampled, so more sites may exist in the named files, and a named site may already be gone. Keep output bytes and behaviour identical, including error text and exit codes. Keep the four quality gates (100% line and branch coverage, complexity at most 10, CRAP at most 30) on every library touched, and keep or add unit tests in the library's own .UnitTests project (test files may be added there). No new package; the BCL is part of the SDK. ADR-1639 tier 1: universal primitives call the BCL unless a reason is stated.

## Acceptance criteria

- [x] Each named file reads and writes 16 and 32-bit big-endian values with BinaryPrimitives (ReadUInt16BigEndian, WriteUInt32BigEndian and the like); no (b << 8) | b style assembly of those widths remains in it.
- [x] Any 24-bit value in these files stays hand-built and is noted in a comment.
- [x] Existing tests pass unchanged; wire bytes of SOCKS4, SOCKS5, GSSAPI negotiation, DNS query and session packing are identical (pinned by existing or new byte-exact tests).
- [x] dotnet build of Curl.Networking.UnitLibrary with -warnaserror is clean and fast tests of Curl.Networking.UnitTests pass.
- [x] Measure-CodeQuality.ps1 on Curl.Networking.UnitLibrary shows all four gates met.

## Notes

BCL survey: BinaryPrimitives is the universal primitive. Bounds-check behaviour (short buffers) must match the old code's error path, not throw a new exception type.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: d45a9712 9ec9ba08 6a8b81a0 fac1b787 68dac037.
- 2026-12-16: Replaced the shift-and-mask 16-bit big-endian reads and writes in Socks4Handshake, Socks5Handshake, Socks5GssapiNegotiation, SessionTicketRecordDetector, DnsQueryEncoder and TlsSessionPacking with BinaryPrimitives (same bytes, same truncation of out-of-range ints by (ushort) casts). No 24-bit value occurs in these files (those in ServerHandshakeRecordReader stay hand-built, out of scope). Existing byte-exact tests unchanged and green (Curl.Networking.UnitTests 5832 passed).
- 2026-12-16: Doing -> Done. Done: 16-bit big-endian reads and writes in six Curl.Networking files use BinaryPrimitives; build clean, Networking.UnitTests 5832 passed, quality gates met (0 failing members).
