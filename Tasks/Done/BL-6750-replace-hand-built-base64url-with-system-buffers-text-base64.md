---
id: BL-6750
title: Replace hand-built base64url with System.Buffers.Text.Base64Url
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/PrivacyPass/Curl.Extension.PrivacyPass.UnitLibrary/Wire/Base64Url.cs, Extended/Features/PrivacyPass/Curl.Extension.PrivacyPass.UnitLibrary/Tokens/PrivacyPassIssuance.cs, Extended/Features/PrivacyPass/Curl.Extension.PrivacyPass.UnitLibrary/Wire/PrivateTokenChallengeHeader.cs, Extended/Features/PrivacyPass/Curl.Extension.PrivacyPass.UnitLibrary/Options/PrivacyPassIssuerDirectory.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Wire/Protobuf/Curl.Protobuf.UnitLibrary/Json/ProtobufJsonScalars.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6750 — Replace hand-built base64url with System.Buffers.Text.Base64Url

## Goal

The base64url encoders and decoders in PrivacyPass, HTTP/2 and the Protobuf JSON reader call System.Buffers.Text.Base64Url instead of hand-built alphabets.

## Context

ADR-1639. The Dpop and OAuth2 extensions already use Base64Url; follow their calls. Sites: Wire/Base64Url.cs in PrivacyPass (the hand-built type) and its callers PrivacyPassIssuance.cs, PrivateTokenChallengeHeader.cs and PrivacyPassIssuerDirectory.cs; Http2Session.cs near line 131 (the HTTP2-Settings header value, curl sends it unpadded base64url); ProtobufJsonScalars.cs near line 239 (protobuf JSON bytes must accept both the standard and the URL-safe alphabet, padded or not).

Verify every site with a fresh grep first: the survey that found these sampled, so more sites may exist in the named files, and a named site may already be gone. Keep output bytes and behaviour identical, including error text and exit codes. Keep the four quality gates (100% line and branch coverage, complexity at most 10, CRAP at most 30) on every library touched, and keep or add unit tests in the library's own .UnitTests project (test files may be added there). No new package; the BCL is part of the SDK. ADR-1639 tier 1: universal primitives call the BCL unless a reason is stated.

## Acceptance criteria

- [x] No hand-built base64url encode or decode loop remains in the PrivacyPass library; Wire/Base64Url.cs is deleted or reduced to a thin call of System.Buffers.Text.Base64Url, and its callers behave as before (named existing PrivacyPass tests pass).
- [x] Http2Session.cs builds the HTTP2-Settings value with Base64Url, and a unit test pins the exact unpadded bytes for a known SETTINGS payload.
- [x] ProtobufJsonScalars.cs either uses the BCL and still accepts both alphabets, padded and unpadded, pinned by tests for each of the four combinations, or keeps its code with a comment stating why the BCL cannot keep that leniency.
- [x] dotnet build of PrivacyPass, Http and Protobuf UnitLibrary projects with -warnaserror is clean and their fast tests (TestCategory!=Integration) pass.
- [x] Measure-CodeQuality.ps1 on those libraries shows all four gates still met.

## Notes

BCL survey: System.Buffers.Text.Base64Url (.NET 9+) is the universal primitive here. Protobuf leniency (mixed alphabet) is not a BCL feature; normalise the alphabet first if that is cheaper than keeping the loop. Touches lists the sources; test files go in the matching .UnitTests projects.

Done: PrivacyPass Wire/Base64Url.cs is now a thin wrapper of System.Buffers.Text.Base64Url (decode trims trailing '=' and reports invalid text through OperationStatus, since TryDecodeFromChars throws on bad characters; standard-alphabet text is still refused). Http2Session.UpgradeSettings uses Base64Url.EncodeToString; the existing Http2SessionTests pin AAMAAABkAAQAAQAAAAIAAAAA. ProtobufJsonScalars.ReadBytes maps +/ to -_ , trims '=' and decodes with the BCL, keeping both alphabets padded or not; two DataRows added for the missing combinations.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 95f83007 871fe290 ed17544a d3bdd217 3981dbef.
- 2026-12-16: Doing -> Done. Base64Url from the BCL in PrivacyPass, Http2Session and Protobuf JSON; gates met
