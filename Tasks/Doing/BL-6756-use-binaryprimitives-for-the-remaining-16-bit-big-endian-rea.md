---
id: BL-6756
title: Use BinaryPrimitives for the remaining 16-bit big-endian reads in Curl.Networking
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/DerCertificateFile.cs, Transfer/Networking/Curl.Networking.UnitLibrary/DnsAnswerReader.Name.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsRecordHeaderTap.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6756 — Use BinaryPrimitives for the remaining 16-bit big-endian reads in Curl.Networking

## Goal

Remaining 16-bit big-endian reads in Curl.Networking use System.Buffers.Binary.BinaryPrimitives instead of shift-and-mask code.

## Context

ADR-1639, follow-up to BL-6752. A fresh grep of Transfer/Networking/Curl.Networking.UnitLibrary (2026-12-16) finds these remaining sites: TlsRecordHeaderTap.cs:45 (`(_header[3] << 8) | _header[4]`, a plain 16-bit read); DnsAnswerReader.Name.cs:53 (a 14-bit compression pointer, `((message[position] & 0x3F) << 8) | message[position + 1]`: read the 16-bit value with BinaryPrimitives and mask it with 0x3FFF); DerCertificateFile.cs:125 (`length = (length << 8) | contents[index]` in a loop over a DER long-form length of 1 to n bytes: variable width, so judge whether it is a fixed 16 or 32-bit read; if not, leave it hand-built and say why in a comment). ServerHandshakeRecordReader.cs lines 199, 230 and 253 are 24-bit lengths and stay hand-built. Re-grep first: a site may be gone or new ones may exist. Keep output bytes and behaviour identical, including error text and exit codes, and a short buffer must take the old error path, not throw a new exception type. Keep the four quality gates on Curl.Networking.UnitLibrary and keep or add unit tests in Curl.Networking.UnitTests. No new package.

## Acceptance criteria

- [ ] Each named file reads 16-bit big-endian values with BinaryPrimitives (ReadUInt16BigEndian and the like); no (b << 8) | b assembly of that width remains in it, except a variable-width DER length that stays hand-built with a comment saying why.
- [ ] The 24-bit lengths in ServerHandshakeRecordReader.cs stay hand-built and untouched (not in touches).
- [ ] Existing tests pass unchanged; DNS name decoding, TLS record header tapping and DER certificate parsing give identical results (pinned by existing or new tests, including short-buffer cases).
- [ ] dotnet build of Curl.Networking.UnitLibrary with -warnaserror is clean and fast tests of Curl.Networking.UnitTests pass.
- [ ] Measure-CodeQuality.ps1 on Curl.Networking.UnitLibrary shows all four gates met.

## Notes

BCL survey: BinaryPrimitives is the universal primitive (ADR-1639 tier 1).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 2cd35a17 0d9b582e 2d691153 fac1b787 68dac037.
