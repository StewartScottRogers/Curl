---
id: BL-6743
title: IMAP, POP3, SMTP and LDAP no longer offer NTLM, as curl 8.24.0 dropped it
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-6742]
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/SaslAuthenticator.cs, Security/Authentication/Curl.Authentication.UnitLibrary/SaslMechanismRanking.cs, Security/Authentication/Curl.Authentication.UnitTests, Original/Protocols/Imap, Original/Protocols/Pop3, Original/Protocols/Smtp, Original/Protocols/Ldap]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6743 — IMAP, POP3, SMTP and LDAP no longer offer NTLM, as curl 8.24.0 dropped it


## Goal

Curl's mail and LDAP handlers never offer or answer NTLM, as curl 8.24.0's do not.

## Context

ADR-1641 decision 2. In the 8.24.0 tarball, `lib/curl_sasl.c` and `lib/ldap.c` have no NTLM left:
only the unused `SASL_MECH_NTLM` bit stays in `lib/curl_sasl.h`. Read those two files at tag
`curl-8_24_0` for what is left of the ranking, of `AUTH=NTLM` in the login options, and of the
WinLDAP bind kinds (ADR-1246 describes the 8.22.0 ones), and follow them.

NTLM here does not come back as an extension (ADR-1641): remove the code rather than hide it, except
what another library still uses (`Curl.Ntlm` serves SMB and BL-6744).

Upstream's related cases are test5033 to test5037 (IMAP GSSAPI and PLAIN preferences) at
`curl-8_24_0`. Their behaviour change, "sasl: avoid automatic GSSAPI selection with password", is in
the same file; make it here.

## Acceptance criteria

- [x] An IMAP, POP3 or SMTP server offering only `NTLM` gets no NTLM answer, and the exit code matches 8.24.0's source; pinned per library.
- [x] `--login-options AUTH=NTLM` does what 8.24.0's `curl_sasl.c` does with an unknown mechanism, pinned in a unit test.
- [x] The LDAP handler has no NTLM bind, and the bind kind for each auth mask follows 8.24.0's `lib/ldap.c`; ADR-1246 is amended if it changes.
- [x] With a password given, GSSAPI is not chosen by itself, as test5033 and test5036 expect; pinned in `Curl.Authentication.UnitTests`.
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Decided in ADR-1643 (amends ADR-1246). NTLM is gone from SASL ranking and exchange, the four known-mechanism lists, `LdapBindKind` and the OpenLDAP bind; `AUTH=NTLM` is an unknown mechanism, exit 3 (49 for OpenLDAP). WinLDAP's Negotiate-with-no-SASL-mechanism Sicily fallback is kept as WinLDAP behaviour. GSSAPI with a non-empty password is chosen off Windows only with `RequiredMechanism=GSSAPI` (IMAP `AUTH=GSSAPI` alone, LDAP when GSSAPI is the sole allowed mechanism; POP3 already). Known approximation: SMTP `RequiredMechanism` is the first `AUTH=` value, so `AUTH=GSSAPI;AUTH=PLAIN` is not distinguished from GSSAPI alone.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 70645059 d68d39f3 a4bb853e 30f2973e 44447f62.
- 2026-12-16: Done. ADR-1643; NTLM removed from SASL and LDAP, GSSAPI-with-password rule added; Authentication, Imap, Pop3, Smtp, Ldap libraries hold all four gates.
- 2026-12-16: Doing -> Done. NTLM removed from SASL and LDAP, GSSAPI-with-password rule added, ADR-1643; gates hold
