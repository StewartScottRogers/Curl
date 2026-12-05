---
id: BL-6273
title: Windows --negotiate --delegation asks SSPI for delegation and mutual authentication, as curl 8.23.0 spnego_sspi.c does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Authentication.UnitLibrary/SecurityContextRouter.cs, Curl.Authentication.UnitTests/SspiNegotiateDelegationTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6273 — Windows --negotiate --delegation asks SSPI for delegation and mutual authentication, as curl 8.23.0 spnego_sspi.c does

## Goal

On Windows, `--negotiate --delegation <level>` asks SSPI for delegation and for mutual authentication,
as curl 8.23.0's SSPI code does, and ADR-0188 says what curl does.

## Context

BL-6219 (fitness finding STD-259, commit `913187eb4e`, ADR-1535) made HTTP Negotiate ask for
mutual authentication. On Windows the router turns that off for Negotiate, because ADR-0188 says
curl's SSPI code drops `--delegation`.

The BL-6219 lane read curl 8.23.0's `lib/vauth/spnego_sspi.c` and found that it does read
`--delegation`. When delegation is set, it asks for `ISC_REQ_DELEGATE | ISC_REQ_MUTUAL_AUTH`.
That contradicts ADR-0188.

Read `spnego_sspi.c` (and `krb5_sspi.c` for SASL) at `curl-8_23_0`. Confirm which context
request flags curl passes to `InitializeSecurityContext` for each `--delegation` level (`none`,
`policy`, `always`). Then make the Windows route pass the same flags, and correct ADR-0188 with a
note that points to this task. A real Kerberos server on Windows is not needed: pin the flags
through the router's request, as BL-6219's `MutualAuthenticationRequestTests` do.

## Acceptance criteria

- [x] Notes quote the flag lines in `spnego_sspi.c` at `curl-8_23_0`, for each `--delegation` level.
- [x] `SspiNegotiateDelegationTests` pins that, on the Windows route, each level asks for the flags curl asks for, mutual authentication included when delegation is set.
- [x] ADR-0188's statement about SSPI and `--delegation` is corrected, and ADR-1535 still holds for every other route.
- [x] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Authentication.UnitTests`. `Measure-CodeQuality.ps1 -Library Curl.Authentication.UnitLibrary` shows 0 failing members.

## Notes
- `curl-8_23_0` `lib/vauth/spnego_sspi.c` lines 244-246: `DWORD sspi_flags = ISC_REQ_CONFIDENTIALITY;` then `if(data->set.gssapi_delegation & CURLGSSAPI_DELEGATION_FLAG) sspi_flags |= ISC_REQ_DELEGATE | ISC_REQ_MUTUAL_AUTH;`. `src/tool_paramhlp.c` `delegation()`: `none` = `CURLGSSAPI_DELEGATION_NONE` (0), `policy` = `CURLGSSAPI_DELEGATION_POLICY_FLAG` (1<<0), `always` = `CURLGSSAPI_DELEGATION_FLAG` (1<<1). So `none` and `policy` ask only confidentiality; `always` adds `ISC_REQ_DELEGATE | ISC_REQ_MUTUAL_AUTH`. `krb5_sspi.c` has no delegation read (mutual only from its `mutual_auth` parameter, lines 195-196).
- The task's `touches` names `SecurityContextRouter.cs`, which does not exist; the router is `Curl.Authentication.UnitLibrary/RoutingSecurityContextFactory.cs`, changed there. `SystemSecurityContextFactory` already maps `Always` to `TokenImpersonationLevel.Delegation` (ISC_REQ_DELEGATE) and `MutualAuthentication` to `RequireMutualAuthentication` (ISC_REQ_MUTUAL_AUTH).
- `SspiNegotiateDelegationTests` (5 cases): Windows Negotiate none/policy ask `None` + no mutual, always asks `Always` + mutual; Kerberos and NTLM never pass delegation and keep the caller's mutual choice. `RoutingSecurityContextFactoryTests` Windows-delegation test narrowed to Kerberos and NTLM.
- ADR-0188 and ADR-1535 each got a dated correction section (README row of ADR-0188 reworded); ADR-1535 holds for every other route. Library CLAUDE.md sentence corrected.
- Measured: whole-solution `dotnet build` 0 warnings 0 errors; `Curl.Authentication.UnitTests` fast tests 1073 passed, 0 failed, 6 skipped. `Measure-CodeQuality.ps1 -Library Curl.Authentication.UnitLibrary`: line 100%, branch 100%, 445 members, 0 failing, worst CRAP 10. Its own test run aborts on the known-flaky Networking/Conformance TLS tests (BL-6275 family; the Windows chain-build error), so coverage came from a `Curl.Authentication.UnitTests` run with the script's own collector arguments, scored with `-SkipTestRun -ResultsDirectory`. The first version of the router branch measured complexity 12, so the SSPI branch moved into `CreateSspiContext`.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e5fcb3e4 89b02d12 041c4c4d c4c042fa.
- 2026-12-03: Doing -> Done. All criteria met; SSPI Negotiate now asks delegate and mutual for --delegation always, as spnego_sspi.c does
