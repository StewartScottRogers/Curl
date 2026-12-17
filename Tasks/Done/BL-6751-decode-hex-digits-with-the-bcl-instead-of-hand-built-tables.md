---
id: BL-6751
title: Decode hex digits with the BCL instead of hand-built tables
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/HttpMessageSignatures/Curl.HttpMessageSignatures.UnitLibrary/HttpSignatureKey.cs, Transfer/Engine/Curl.Engine.UnitLibrary/UrlPartText.cs, Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileUrlPath.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpRequestFile.cs, Hosts/Libcurl/Libcurl/Misc/Strings/CurlStrings.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlIPv4Address.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6751 — Decode hex digits with the BCL instead of hand-built tables

## Goal

Hex-digit decoding in the named files uses the BCL (Convert.FromHexString, int.Parse with NumberStyles.AllowHexSpecifier, char.IsAsciiHexDigit) instead of hand-built digit tables.

## Context

ADR-1639. Sites: HttpSignatureKey.cs (keep the curl-specific error text on bad hex), UrlPartText.cs, FileUrlPath.cs, TftpRequestFile.cs, Libcurl Misc/Strings/CurlStrings.cs, CurlUrlIPv4Address.cs (0x-prefixed IPv4 parts; curl accepts forms the BCL may reject, so keep that parsing and use the BCL only for the digit value). The percent-escape output tables (upper-case hex digit lookup) are a separate judgement, BL-6755.

Verify every site with a fresh grep first: the survey that found these sampled, so more sites may exist in the named files, and a named site may already be gone. Keep output bytes and behaviour identical, including error text and exit codes. Keep the four quality gates (100% line and branch coverage, complexity at most 10, CRAP at most 30) on every library touched, and keep or add unit tests in the library's own .UnitTests project (test files may be added there). No new package; the BCL is part of the SDK. ADR-1639 tier 1: universal primitives call the BCL unless a reason is stated.

## Acceptance criteria

- [x] Each named file decodes hex digits through a BCL call; no hand-built digit-value switch or table for decoding remains in it.
- [x] Every existing test in the affected .UnitTests projects passes unchanged, and a test per file pins one valid, one invalid-digit and one mixed-case input with the same result as before (error text and CurlExitCode or CURLUcode unchanged).
- [x] dotnet build of each touched project with -warnaserror is clean and fast tests pass.
- [x] Measure-CodeQuality.ps1 on the touched libraries shows all four gates met.

## Notes

BCL survey: char.IsAsciiHexDigit, Convert.FromHexString and int.Parse(NumberStyles.AllowHexSpecifier) cover digit decoding. Percent-decoding, IPv4 part rules and URL error mapping are curl's own behaviour and stay hand-built. If touches block parallelism, an implementer may split by project, but file a new task for it rather than widening this one.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 4c371b8e ab8933c0 72302034 b261af0b.
- 2026-12-16: All six sites now decode hex through byte.Parse/int.Parse with NumberStyles.AllowHexSpecifier (InvariantCulture); HttpSignatureKey keeps its error text, CurlUrlIPv4Address keeps its own part rules. Added mixed-case tests for File, Tftp and IPv4; HttpSignatureKey, UrlPartText and CurlStrings tests already pin valid, mixed-case and invalid input.
- 2026-12-16: Doing -> Done. Six sites decode hex through BCL parse calls; tests and all four gates pass
