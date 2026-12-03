---
id: BL-6259
title: Close GF-0106: An ftps:// transfer whose PROT P is refused carries on in plaintext instead of failing with exit 64
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ftp.UnitLibrary, Curl.Original.Protocol.Ftp.UnitTests]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6259 — Close GF-0106: An ftps:// transfer whose PROT P is refused carries on in plaintext instead of failing with exit 64

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0106 (An ftps:// transfer whose PROT P is refused carries on in plaintext instead of failing with exit 64), so a later gap analysis measures each of `behaviour:test1790` as `match`.

## Context

- Finding: GF-0106, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1790`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1790 (--insecure ftps://host/, server replies '534 Policy denies SSL' to PROT P): <verify><protocol> differs at byte 54 (line 5): expected the end after 'PROT P', got 'PWD', 'EPSV', 'TYPE A', 'LIST', 'QUIT'. Upstream expects <errorcode> 64. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1790

Suggestion, copied from the finding:

In Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, have ProtectDataAsync fail a refused PROT P with exit 64 (RequestedSslLevelFailed) and no QUIT on an implicit ftps:// URL, as it already does under --ssl-reqd. Do this by treating ftps:// as FtpTlsRequirement.AllConnections wherever tlsRequirement is chosen. Keep the plaintext fallback for explicit ftp:// with --ssl.

## Acceptance criteria

- [x] `behaviour:test1790`: Curl answers what curl 8.23.0 answers, `upstream test1790 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

- Fix: `FtpSession.ProtectDataAsync` now ends the transfer with exit 64 (`Requested SSL level failed`) and no `QUIT` when `PROT P` is refused on any `ftps://` URL (whatever `--ssl` says) as well as under `--ssl-reqd`, so no data ever moves in plaintext over an `ftps://` transfer. A refused `PROT C` (`--ftp-ssl-control`) still carries on, and `--ssl` on `ftp://` keeps its plaintext fallback with its warning. The warning "PROT P refused; data connections stay plaintext" is no longer logged when the refusal ends the transfer (the session end logs the exit 64 as `error`).
- Curl 8.21.0 carried on in plaintext here (the old pinned test said exit 0); curl 8.23.0 (ADR-1528) fails, as upstream test1790 asserts. Decision: follow the upstream case for every `ftps://` URL; behaviour of 8.23.0 under `--ftp-ssl-control` on `ftps://` (PROT C refused) was not measurable here and is left as it was.
- Unit tests (FtpProtocolHandlerTlsTests): `ExecuteAsync_FtpsUrlWithProtRefused_EndsWithExit64WithoutQuit` (test1790's exchange), `ExecuteAsync_FtpsUrlUnderSslWithProtRefused_EndsWithExit64WithoutQuit`, `ExecuteAsync_FtpsUrlUnderFtpSslControlWithProtCRefused_CarriesOn`, `ExecuteAsync_SslWithProtRefused_TransfersTheDataInPlaintextAndWarns`; FtpProtocolHandlerDiagnosticLogTests' ftps case now pins no plaintext warning and one `UseSslFailed (64)` error line.
- Upstream test1790: the in-repo corpus has no test1790 (it is new in 8.23.0). Copied the 8.23.0 case in temporarily and ran `CURL_UPSTREAM_CASE=1790 dotnet test Curl.Conformance.UnitTests --filter TestCategory=Manual`: "test1790 passes". The copy was removed again; adding 8.23.0 cases to the corpus is its own work. Only a later gap run can measure `behaviour:test1790` as `match` (ADR-0433).
- No option was added or changed, so `--ai-help` needs no change.
- Measured: `dotnet build Curl.slnx -warnaserror` 0 errors; `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Ftp.UnitLibrary`: 100% line, 100% branch, 0 failing members (worst CRAP 10), its run of 17 affected fast-test projects all green (Ftp 1422 passed, Console 3592, Conformance 4413, Libcurl 1561, Api 1040, Mcp 665, Engine 3364, and the rest). The first criterion is ticked on the upstream case passing through the conformance runner; the `match` itself waits on the next gap run.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 73eaa478 1fd5de8c 28346828.
- 2026-12-02: Doing -> Done. An ftps:// transfer whose PROT P is refused now ends with exit 64 and no QUIT, as curl 8.23.0 does (upstream test1790 passes)
