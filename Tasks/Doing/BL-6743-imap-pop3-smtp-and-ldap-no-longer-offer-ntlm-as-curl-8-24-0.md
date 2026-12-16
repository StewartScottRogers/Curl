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
completed:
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

- [ ] An IMAP, POP3 or SMTP server offering only `NTLM` gets no NTLM answer, and the exit code matches 8.24.0's source; pinned per library.
- [ ] `--login-options AUTH=NTLM` does what 8.24.0's `curl_sasl.c` does with an unknown mechanism, pinned in a unit test.
- [ ] The LDAP handler has no NTLM bind, and the bind kind for each auth mask follows 8.24.0's `lib/ldap.c`; ADR-1246 is amended if it changes.
- [ ] With a password given, GSSAPI is not chosen by itself, as test5033 and test5036 expect; pinned in `Curl.Authentication.UnitTests`.
- [ ] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 70645059 d68d39f3 a4bb853e 30f2973e 44447f62.
