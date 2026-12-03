---
id: BL-6300
title: Port libtest 2095 and pass upstream cases 2095 and 1689 on Linux
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib2095.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
---
# BL-6300 â€” Port libtest 2095 and pass upstream cases 2095 and 1689 on Linux

## Goal

Upstream cases test2095 and test1689 pass through the conformance harness on Linux and are listed in `PassingUpstreamCases.txt`.

## Context

This is a follow-up from BL-6283 (deferred 2026-12-03, commit `bfe57f844a`). On Windows, both cases are correctly gated, by `!Schannel` and `Debug !win32`.

- **test2095** is skipped on every platform because libtest program 2095 is not ported. Port it from `tests/libtest/lib2095.c` at the curl-8_23_0 tag. It is one file that registers itself in the `LibTestPrograms` table.
- **test1689** has a styled-output stand-in, but nobody has run it on a real Unix. With the harness forced to Unix on Windows, it failed only because the styling code still detects Windows.

WSL Ubuntu on this machine has a .NET SDK 10.0.404 under `~/.dotnet10`, as BL-6272 found. Run `Curl.Conformance.UnitTests` there with `CURL_UPSTREAM_CASE=<n>` and `--filter "TestCategory=Manual"`.

## Acceptance criteria

- [ ] Libtest 2095 is ported with unit tests, and upstream test2095 passes through the manual runner (in WSL if it is gated off on Windows). The case is in `PassingUpstreamCases.txt`.
- [ ] Upstream test1689 passes through the manual runner in WSL and is in `PassingUpstreamCases.txt`. Or Notes give the measured reason it cannot, and the case stays out.
- [ ] `dotnet build -warnaserror` is clean, the Conformance fast tests are green on Windows, and every changed library's own test project with the quality collector shows the changed members passing.

## Notes

Interrupted by a machine reboot; unfinished work is on the pushed branch `wip/bl-6300` (commit "wip(conformance): port lib2095 ..."), never on work/dark-factory. Start from that branch (merge or cherry-pick it).

Done on the branch:
- `Lib2095` ported (Curl.Conformance.LibTest.UnitLibrary/Lib2095.cs), registered in `LibTestPrograms`, with `Lib2095Tests` (LibTest fast tests 1443 passed before the later changes).
- Case 2095 first failed in WSL (Ubuntu, .NET 10.0.404, `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` because WSL has no ICU): TLS handshake sent no usable client certificate because `CURLOPT_SSLCERT_BLOB` and `CURLOPT_SSLKEY_BLOB` were accepted by Libcurl but never reached the TLS layer. Fixed: `TlsClientOptions.ClientCertificateBlob` and `PrivateKeyBlob`, mapped in `TlsClientOptionsMapping.Of`, loaded by `ClientCertificateLoader` (PEM, DER, PKCS#12 from memory), part of `SslStreamSessionPartitions.VerificationKey`; tests in `ClientCertificateLoaderBlobTests` and `TlsClientOptionsMappingTests` (Networking fast tests 5263 passed). After that, upstream test2095 PASSED in WSL through the manual runner.
- Case 1689 in WSL (real Linux): fails, not a product bug in the styling code but the harness: `CurlComposition.CreateRunner` (the harness overload) never set `terminalRendersStyles`, so no header was styled. The branch passes `terminalRendersStyles: standardOutputIsTerminal && !OperatingSystem.IsWindows()`. Not yet re-run in WSL.

Remaining:
- Re-run 1689 and 2095 in WSL (`CURL_UPSTREAM_CASE=<n>`, filter `TestCategory=Manual`), then add 2095 and 1689 to `PassingUpstreamCases.txt` for those that pass.
- A Curl.Console unit test for the harness overload with `standardOutputIsTerminal: true` (branch coverage of the new `&&`), e.g. with an answering dialer as in CurlCommandRunnerDialingDohTests.
- Whole-solution `dotnet build -warnaserror`, Conformance and LibTest fast tests on Windows, Measure-CodeQuality.ps1 for Curl.Networking, Curl.Engine, Curl.Console (100% line and branch, complexity at most 10 per method, CRAP at most 30; `LoadFromBlobsAsOpenSslBuild` and the refactored loader members are new). Tick the criteria only after that.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 5455ac83 2bdbe08e 43ed1f19.
- 2026-12-03: Doing -> Backlog. machine reboot; unfinished work pushed on wip/bl-6300, see Notes
