---
id: BL-6537
title: Fall back to the system GSS-API route under --delegation policy when the hand-built route cannot read the credential cache
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6486]
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/RoutingSecurityContextFactory.cs, Security/Authentication/Curl.Authentication.UnitTests/RoutingSecurityContextFactoryTests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6537 — Fall back to the system GSS-API route under --delegation policy when the hand-built route cannot read the credential cache

## Goal

Off Windows, `--negotiate` (or `--krb`) with `--delegation policy` still authenticates when the user's credential cache is one only the system GSS-API library can read (KCM, KEYRING, API). It delegates by policy when the hand-built route can read the cache, and falls back to the system route, which does not delegate, when it cannot.

## Context

BL-6486 (STD-332, ADR-1554) routes an off-Windows Negotiate or Kerberos request with `--delegation policy` straight to the hand-built Kerberos route, because the system GSS-API route cannot ask for delegation by policy. The hand-built route reads only FILE credential caches. Fedora and RHEL default to `KCM:` (sssd-kcm), and some setups use `KEYRING:`. On those systems `--delegation policy` now finds no credentials and the transfer fails where it worked before BL-6486 (undelegated, through the system route). BL-6486's lane noted this in its report as unverified.

curl's GSS-API build with `--delegation policy` sets `GSS_C_DELEG_POLICY_FLAG` when the library supports it, and otherwise authenticates without delegation; it never fails for want of delegation. So falling back to the system route is closer to curl than failing.

Where to start: `Security/Authentication/Curl.Authentication.UnitLibrary/RoutingSecurityContextFactory.cs` (the `policy` branch added by BL-6486) and ADR-1554.

## Acceptance criteria

- [ ] Off Windows, with `--delegation policy` and a credential cache the hand-built route cannot read (KCM, KEYRING or any non-FILE `KRB5CCNAME`, or a FILE cache that does not exist while the system route has credentials), the request goes through the system GSS-API route and authenticates; a test in `Security/Authentication/Curl.Authentication.UnitTests/RoutingSecurityContextFactoryTests.cs` pins it with fake factories.
- [ ] With a FILE cache the hand-built route can read, `--delegation policy` still goes to the hand-built route and delegates when the ticket is ok-as-delegate (BL-6486's `FitnessStd332Tests` still pass unchanged).
- [ ] `--delegation always`, `none` and Windows routing are unchanged (their existing tests pass unchanged).
- [ ] ADR-1554 gains an amendment recording the fallback, marked "Decided by Claude under Stewart's delegation".
- [ ] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 74675c98 12ddcfcd 8004b919 1109f991 b3e3210a efc6e1b7.
