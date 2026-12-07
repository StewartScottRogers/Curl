---
id: BL-6537
title: Fall back to the system GSS-API route under --delegation policy when the hand-built route cannot read the credential cache
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6486]
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/RoutingSecurityContextFactory.cs, Security/Authentication/Curl.Authentication.UnitLibrary/FallbackSecurityContext.cs, Security/Authentication/Curl.Authentication.UnitLibrary/CLAUDE.md, Documentation/Planning/Decisions/ADR-1554-off-windows-delegation-policy-takes-the-hand-built-kerberos-route-because-system-gss-api-cannot-ask-it.md, Security/Authentication/Curl.Authentication.UnitTests/RoutingSecurityContextFactoryTests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6537 — Fall back to the system GSS-API route under --delegation policy when the hand-built route cannot read the credential cache

## Goal

Off Windows, `--negotiate` (or `--krb`) with `--delegation policy` still authenticates when the user's credential cache is one only the system GSS-API library can read (KCM, KEYRING, API). It delegates by policy when the hand-built route can read the cache, and falls back to the system route, which does not delegate, when it cannot.

## Context

BL-6486 (STD-332, ADR-1554) routes an off-Windows Negotiate or Kerberos request with `--delegation policy` straight to the hand-built Kerberos route, because the system GSS-API route cannot ask for delegation by policy. The hand-built route reads only FILE credential caches. Fedora and RHEL default to `KCM:` (sssd-kcm), and some setups use `KEYRING:`. On those systems `--delegation policy` now finds no credentials and the transfer fails where it worked before BL-6486 (undelegated, through the system route). BL-6486's lane noted this in its report as unverified.

curl's GSS-API build with `--delegation policy` sets `GSS_C_DELEG_POLICY_FLAG` when the library supports it, and otherwise authenticates without delegation; it never fails for want of delegation. So falling back to the system route is closer to curl than failing.

Where to start: `Security/Authentication/Curl.Authentication.UnitLibrary/RoutingSecurityContextFactory.cs` (the `policy` branch added by BL-6486) and ADR-1554.

## Acceptance criteria

- [x] Off Windows, with `--delegation policy` and a credential cache the hand-built route cannot read (KCM, KEYRING or any non-FILE `KRB5CCNAME`, or a FILE cache that does not exist while the system route has credentials), the request goes through the system GSS-API route and authenticates; a test in `Security/Authentication/Curl.Authentication.UnitTests/RoutingSecurityContextFactoryTests.cs` pins it with fake factories.
- [x] With a FILE cache the hand-built route can read, `--delegation policy` still goes to the hand-built route and delegates when the ticket is ok-as-delegate (BL-6486's `FitnessStd332Tests` still pass unchanged).
- [x] `--delegation always`, `none` and Windows routing are unchanged (their existing tests pass unchanged).
- [x] ADR-1554 gains an amendment recording the fallback, marked "Decided by Claude under Stewart's delegation".
- [x] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

**Cause.** ADR-1554 (BL-6486) sent an off-Windows Negotiate or Kerberos `--delegation policy` request only to the hand-built route, with no way back, so a credential cache the hand-built route cannot open (KEYRING:, API:, a missing FILE cache) answered `NoCredentials` where the system GSS-API route would have authenticated undelegated, as curl does when its GSS-API cannot delegate by policy.

**Fix.** `FallbackSecurityContext` now takes the first-step status that hands the exchange over. `RoutingSecurityContextFactory` builds `policy` as hand-built first, falling back to the system route (credentials stripped, no delegation per ADR-0188) only when the hand-built first step answers `NoCredentials`; the system-first order keeps `NoMechanism`. ADR-1554 gained an amendment; the library CLAUDE.md says so. Note that the hand-built route already reads `FILE:`, `DIR:` and `KCM:` caches (`CredentialCacheStore`), so the undelegated fallback is limited to the other cache types.

**Measured.** New tests in `RoutingSecurityContextFactoryTests`: policy with a hand-built `NoCredentials` first step runs the whole exchange on the system route (Negotiate and Kerberos, hand-built context disposed, both given the credential-less request); policy with a readable cache never asks the system route and a later `NoCredentials` does not fall back; `Refused`, `MalformedToken`, `NoMechanism` from the hand-built route are answered without the system route; `none` with a system `NoCredentials` does not fall back. `FitnessStd332Tests`, `HandBuiltSecurityContextFactoryTests.Delegation` and the existing routing tests pass unchanged. `dotnet build Curl.slnx -warnaserror` clean; Curl.Authentication.UnitTests fast tests 1088 passed, 6 skipped (OS-conditioned), 0 failed; `Measure-CodeQuality.ps1 -Library Curl.Authentication.UnitLibrary` lists nothing changed.

**Not measured.** A real Linux `KEYRING:` or `KCM:` cache with MIT GSS-API and a live KDC: the first criterion is ticked on its own named check, the fake-factory test. A Linux host with `KRB5CCNAME=KEYRING:persistent:<uid>` holding a TGT, running `curl --negotiate -u : --delegation policy` against an SPNEGO server, would verify it end to end.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 74675c98 12ddcfcd 8004b919 1109f991 b3e3210a efc6e1b7.
- 2026-12-07: Doing -> Done. Off-Windows --delegation policy falls back to the system GSS-API route when the hand-built route finds no credentials (ADR-1554 amendment); unit-tested with fake factories.
