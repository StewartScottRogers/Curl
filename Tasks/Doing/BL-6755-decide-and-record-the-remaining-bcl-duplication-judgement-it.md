---
id: BL-6755
title: Decide and record the remaining BCL-duplication judgement items (Crc32C, Md4, hex tables, pinned key base64)
priority: Normal
assignee: Claude
pipeline: docs
depends-on: [BL-6751]
touches: [Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitLibrary/Wire/Crc32C.cs, Extended/Features/DeltaDownload/Curl.Extension.DeltaDownload.UnitLibrary/Md4.cs, Transfer/Engine/Curl.Engine.UnitLibrary/UrlPartText.cs, Transfer/Engine/Curl.Engine.UnitLibrary/UrlPartSetter.cs, Hosts/Libcurl/Libcurl/Misc/Strings/CurlStrings.cs, Transfer/Networking/Curl.Networking.UnitLibrary/PinnedPublicKey.cs, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-16
completed:
---
# BL-6755 — Decide and record the remaining BCL-duplication judgement items (Crc32C, Md4, hex tables, pinned key base64)

## Goal

Each remaining BCL-duplication judgement item is decided and the decision recorded (code comment, ADR note, or the swap itself): Kafka Crc32C, DeltaDownload Md4, percent-escape hex tables, and PinnedPublicKey base64 validation.

## Context

ADR-1639. Items: (1) Kafka Wire/Crc32C.cs duplicates Crc32Checksum in Protocols/Abstractions; System.IO.Hashing is a package (ADR-0070) so hand-built is allowed, but decide whether Kafka should reuse the shared one (an extended protocol may reference Curl.Protocol.Abstractions per VerifyExtensionIsolation in Directory.Build.props). (2) Extended/Features/DeltaDownload Md4.cs duplicates Security/Cryptography Md4.cs; Directory.Build.props forbids an extension only from referencing original protocol libraries and other extensions, so decide whether DeltaDownload may reference Curl.Cryptography.UnitLibrary and drop its copy. (3) Percent-escape HexDigits tables in UrlPartText.cs, UrlPartSetter.cs and CurlStrings.cs: decide Convert.ToHexString or keep (curl emits upper-case, %XX). (4) PinnedPublicKey.cs hand-checks the base64 alphabet; decide whether Base64.IsValid replaces it without changing which pins curl accepts. Each item is decided by the standing rules (behaviour match first, simplest thing) as Claude under Stewart's delegation.

Verify every site with a fresh grep first: the survey that found these sampled, so more sites may exist in the named files, and a named site may already be gone. Keep output bytes and behaviour identical, including error text and exit codes. Keep the four quality gates (100% line and branch coverage, complexity at most 10, CRAP at most 30) on every library touched, and keep or add unit tests in the library's own .UnitTests project (test files may be added there). No new package; the BCL is part of the SDK. ADR-1639 tier 1: universal primitives call the BCL unless a reason is stated.

## Acceptance criteria

- [ ] Each of the four items is either swapped to the shared or BCL code, or keeps its code with a one-line reason in a comment or in an ADR marked Decided by Claude under Stewart's delegation.
- [ ] If Kafka or DeltaDownload now references a shared library, the duplicate file is deleted, tests pass and VerifyExtensionIsolation stays green (dotnet build of that project with -warnaserror).
- [ ] Hex-table and PinnedPublicKey changes keep byte-identical output and pass existing tests; a test pins any new base64 edge case.
- [ ] The ADR index entry is added if an ADR is written.
- [ ] Measure-CodeQuality.ps1 on every changed library shows all four gates met.

## Notes

Depends on BL-6751 because both touch UrlPartText.cs and CurlStrings.cs. BCL survey: Convert.ToHexString, Base64.IsValid; Crc32 and Md4 are hand-built by decision (ADR-0070, no package).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 975cabde a80ee919 399b4708 39d6ca5c 736cf983.
