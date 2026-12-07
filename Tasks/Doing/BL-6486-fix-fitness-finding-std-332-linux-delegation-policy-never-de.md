---
id: BL-6486
title: Fix fitness finding STD-332: Linux `--delegation policy` never delegates, even when the service ticket is ok-as-delegate
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/HandBuiltKerberosSecurityContext.cs, Security/Authentication/Curl.Authentication.UnitTests/FitnessStd332Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6486 — Fix fitness finding STD-332: Linux `--delegation policy` never delegates, even when the service ticket is ok-as-delegate

## Goal

STD-332 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Linux `--delegation policy` never delegates, even when the service ticket is ok-as-delegate. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-332`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (3 runs) · **Area:** HTTP Negotiate, Linux build · **Flag:** silent wrong operation (double-hop delegation quietly fails)
- **Setup:** the KDC and mock B of STD-327 (`/chal` logs the `Authorization` header), plus `kadmin.local -q "modprinc +ok_as_delegate HTTP/evil.test.local"` inside the KDC container. Start each run from a fresh copy of a TGT-only, forwardable ccache.
- **Repro:** `curl-port -s --resolve evil.test.local:29091:127.0.0.1 --negotiate -u : --delegation policy -o /dev/null -w "%{http_code}\n" http://evil.test.local:29091/chal`, then read the token length in B's log.
- **Expected (WSL curl 8.18, MIT GSS-API):** a delegated token (`Negotiate YIIGJQ…`, about 1.5 KB, containing a KRB-CRED), the same as with `--delegation always`.
- **Actual:** an undelegated token (`YIIDCQ…`, about 780 bytes), the same as `--delegation none`. `--delegation always` does delegate.
- **Likely location:** `Security/Authentication/Curl.Authentication.UnitLibrary/HandBuiltKerberosSecurityContext.cs`, `ForwardedTicketGrantingTicketAsync`, checks `ticket.Flags.HasFlag(KerberosTicketFlags.OkAsDelegate)`; the service ticket's flags apparently do not carry ok-as-delegate. Check how the TGS-REP `EncKDCRepPart.flags` are read into `KerberosCredential.Flags`.
- **Acceptance check:** with `+ok_as_delegate`, the repro's token is as large as the `--delegation always` token; without it, it stays small.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] with `+ok_as_delegate`, the repro's token is as large as the `--delegation always` token; without it, it stays small.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Authentication/Curl.Authentication.UnitTests/FitnessStd332Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 5ca52dc9 a566c21a 06ae493a efc6e1b7.
