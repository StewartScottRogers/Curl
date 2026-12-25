---
id: BL-6753
title: Use BinaryPrimitives for big-endian reads and writes in Tls, Kerberos, Http2 and Output
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/TlsSessionCodec.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13RecordLayer.cs, Security/Kerberos/Curl.Kerberos.UnitLibrary/KerberosGssToken.cs, Wire/Http2/Curl.Http2.UnitLibrary/Http2FrameCodec.cs, CommandLine/Output/Curl.Output.UnitLibrary/OpenSslPeerCertificateText.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6753 — Use BinaryPrimitives for big-endian reads and writes in Tls, Kerberos, Http2 and Output

## Goal

Big-endian 16 and 32-bit reads and writes in Tls, Kerberos, Http2 and Output use BinaryPrimitives.

## Context

ADR-1639. Sites: Security/Tls Curl.Tls.UnitLibrary TlsSessionCodec.cs and Tls13RecordLayer.cs; Security/Kerberos KerberosGssToken.cs; Wire/Http2 Http2FrameCodec.cs (the 24-bit frame length has no BCL API and stays hand-built); CommandLine/Output OpenSslPeerCertificateText.cs near lines 608, 622 and 666.

Verify every site with a fresh grep first: the survey that found these sampled, so more sites may exist in the named files, and a named site may already be gone. Keep output bytes and behaviour identical, including error text and exit codes. Keep the four quality gates (100% line and branch coverage, complexity at most 10, CRAP at most 30) on every library touched, and keep or add unit tests in the library's own .UnitTests project (test files may be added there). No new package; the BCL is part of the SDK. ADR-1639 tier 1: universal primitives call the BCL unless a reason is stated.

## Acceptance criteria

- [x] Each named file uses BinaryPrimitives for 16 and 32-bit big-endian values; the Http2 24-bit length stays hand-built with a comment.
- [x] Existing tests pass unchanged; TLS record, session codec, GSS token, HTTP/2 frame and certificate text bytes are identical.
- [x] dotnet build of the four touched libraries with -warnaserror is clean and their fast tests pass.
- [x] Measure-CodeQuality.ps1 on the four libraries shows all four gates met.

## Notes

BCL survey: BinaryPrimitives; 24-bit and varint encodings are not in the BCL.
Replaced hand-built 16-bit big-endian sites in TlsSessionCodec, Tls13RecordLayer, KerberosGssToken and OpenSslPeerCertificateText (Http2 32-bit already used BinaryPrimitives; its 24-bit length kept by hand, now commented).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: b71e6c3a aef5de67 e39b592d f4288886.
- 2026-12-16: Doing -> Done. Big-endian 16-bit reads and writes in Tls, Kerberos and Output use BinaryPrimitives; Http2 24-bit length stays by hand with a comment
