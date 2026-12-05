---
id: BL-6279
title: Port libtest programs 2805, 3233 and 464 (FTP wildcards, RTSP session id, resolver start callback) and their cases to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib2805.cs, Curl.Conformance.LibTest.UnitLibrary/Lib3233.cs, Curl.Conformance.LibTest.UnitLibrary/Lib464.cs, Curl.Conformance.LibTest.UnitTests/Lib2805Tests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
---
# BL-6279 — Port libtest programs 2805, 3233 and 464 (FTP wildcards, RTSP session id, resolver start callback) and their cases to the ratchet

## Goal

Upstream cases test2805, test3233, test464 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: libtest program not ported.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test2805: test2805 is skipped: libtest program not ported
  - test3233: test3233 is skipped: libtest program not ported
  - test464: test464 is skipped: libtest program not ported
- curl 8.23.0 source to compare: tests/libtest/lib2805.c, lib3233.c, lib464.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test2805 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3233 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test464 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

- test2805 and test3233 pass through the manual runner and are on PassingUpstreamCases.txt. Fixes found through them (each with a focused unit test in its own library's `.UnitTests`, ADR-0482): the FTP wildcard download asked for a matched file by its decoded-twice name (now `FtpUrlPath.PercentEncode`, curl's `curl_easy_escape`, as `wc_statemach` in 8.23.0), and kept a listed name holding `/` (now dropped before the match callback, as `ftp_pl_insert_finfo`); an RTSP reply's `Location` was never the report's `RedirectUrl`, so `CURLOPT_FOLLOWLOCATION` did nothing (`RtspRedirectLocation`), and the session ID learned from one origin was sent to another (now `RtspSessionState.SessionIdToSend`, as `rtsp_do`). Harness: the simulated `/fully_simulated/percent/` directory of 8.23.0's `directories.pm`, and rtspd's `swsbounce` memory kept across connections (`RtspBounceMemory`).
- test464 is NOT met, so its criterion stays unticked and the task is Blocked. `Lib464` is ported (with `ILib464DnsServerSocket`, `Lib464DnsServerSocket`, registered in `LibTestPrograms`, 100% covered), but the case's `<features>` are `Debug` and `asyn-rr`, neither of which the matched reference builds report (curl is built without HTTPSRR, ADR-0957, so upstream itself skips test464 there): the manual runner says `test464 is skipped: Curl lacks the feature Debug`. Making it pass would mean adding `Debug` and `asyn-rr` to the case's features for lib464 (the `LibTestOwnFeatures` precedent of lib1662) and building the code `asyn-rr` names: an HTTPS RR resolver-start announce with a non-zero resolver state before an HTTPS record lookup, which Curl does only under `--doh-url` with `TcpConnector.AsksHttpsRecords`, itself off on every platform by ADR-0957. That contradicts the reference builds' feature set rather than matching it, so it needs a decision (either accept the feature-skip as the match, with the criterion reworded, or build asyn-rr resolution), not a code fix.
- Measured: `dotnet build` clean (0 warnings, 0 errors); fast tests green: Curl.Conformance.UnitTests 4443 passed, Curl.Original.Protocol.Ftp.UnitTests 1428, Curl.Original.Protocol.Rtsp.UnitTests 396, Curl.Conformance.LibTest.UnitTests 1294 (before the last added test, 1295 after), Curl.Console.UnitTests 3594, Libcurl.UnitTests 1561, Curl.Engine.UnitTests 3380, none failing. `Measure-CodeQuality.ps1 -Library` for Curl.Conformance.LibTest.UnitLibrary, Curl.Conformance.UnitLibrary, Curl.Original.Protocol.Ftp.UnitLibrary and Curl.Original.Protocol.Rtsp.UnitLibrary: 0 failing members (100% line and branch).

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 9634a4df a597ec72 aa8e2f97 3e765149.
- 2026-12-03: Doing -> Blocked. test464 needs the features Debug and asyn-rr, which the reference builds lack (ADR-0957), so upstream skips it too; Stewart or an interactive session must decide: accept the feature-skip as the match (reword the criterion in Backlog) or build asyn-rr HTTPS RR resolution. test2805 and test3233 pass and lib464 is ported.
- 2026-12-03: Blocked -> Deferred. Decided by Claude under Stewart's delegation: test2805 and test3233 pass and are on the ratchet (5c830a14e4). test464 needs the Debug and asyn-rr features, which the reference builds lack (ADR-0957), so curl skips it too; a feature skip is the matching answer and the gap item should measure excluded, not be built.
