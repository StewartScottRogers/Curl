---
id: BL-7594
title: Let --delegation policy fall back to the system library when the cached Kerberos ticket has expired
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7594 — Let --delegation policy fall back to the system library when the cached Kerberos ticket has expired

## Goal

Off Windows, `--negotiate --delegation policy` with an expired ticket in the cache uses the system GSS-API library again, which can renew it from a client keytab.

## Context

Found by the shift-end review (ADR-0710) of 3edc6eb562..d45e8b6375 on 2026-12-29 (correctness reviewer), by reading; not measured. `RoutingSecurityContextFactory.cs` (about line 61) hands over only on `NoCredentials`. BL-7525 split that error for MIT's texts: `CachedTicketExpired` and no matching ticket now map to `Refused` (`HandBuiltKerberosSecurityContext.cs`, about line 126), so the fallback that ADR-1554's BL-6537 amendment added no longer runs. Trigger: `KRB5_CLIENT_KTNAME` set and an expired default cache; the request ends unauthenticated with 401.

## Acceptance criteria

- [x] An expired cached ticket and a cache without a matching ticket fall back to the system library for `policy`; unit tests pin both, and BL-7525's texts stay.
- [x] What MIT does with an expired cache and a client keytab is checked in its source or measured on Linux, and Notes say which.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- ADR-2038. MIT with an expired cache and a client keytab renews from the keytab: read in MIT 1.22.1's source
  (``acquire_cred.c``: ``kg_cred_time_to_refresh``, ``maybe_get_initial_cred``), not measured with a KDC.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 568e43be 652d9ce5 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52497441752 passed
