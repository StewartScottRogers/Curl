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
completed:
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

- [ ] Notes quote the flag lines in `spnego_sspi.c` at `curl-8_23_0`, for each `--delegation` level.
- [ ] `SspiNegotiateDelegationTests` pins that, on the Windows route, each level asks for the flags curl asks for, mutual authentication included when delegation is set.
- [ ] ADR-0188's statement about SSPI and `--delegation` is corrected, and ADR-1535 still holds for every other route.
- [ ] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Authentication.UnitTests`. `Measure-CodeQuality.ps1 -Library Curl.Authentication.UnitLibrary` shows 0 failing members.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e5fcb3e4 89b02d12 041c4c4d c4c042fa.
