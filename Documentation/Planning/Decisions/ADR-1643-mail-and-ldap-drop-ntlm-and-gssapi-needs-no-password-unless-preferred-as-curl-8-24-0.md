# ADR-1643 — IMAP, POP3, SMTP and LDAP drop NTLM, and GSSAPI is not chosen for a user with a password unless it is preferred

- Status: Accepted
- Date: 2026-12-16
- Task: BL-6743
- Amends: ADR-1246
- Decided by Claude under Stewart's delegation.

## Context

curl 8.24.0 removed NTLM (ADR-1641, ADR-1642). In `lib/curl_sasl.c` no NTLM is left in `mechtable`,
`Curl_sasl_init`, `sasl_choose_*` or `Curl_sasl_is_blocked`, so IMAP, POP3 and SMTP neither offer it nor
recognise it. `ldap_win_bind_auth` in `lib/ldap.c` has no `CURLAUTH_NTLM` branch and `lib/openldap.c`
never had one. The same release changed `sasl_choose_krb5`: where the build is not SSPI, GSSAPI is chosen
only when the user has no non-empty password or GSSAPI is the one mechanism preferred (upstream tests
5033 to 5037).

## Decision

- SASL has no NTLM: `SaslMechanismRanking` has no NTLM entry and `SaslAuthenticator.Begin` accepts GSSAPI
  only for a security context. A server offering only NTLM gets no `AUTH` line; the mail handlers end with
  exit 67, as 8.24.0 does. `--login-options AUTH=NTLM` is an unknown mechanism, so exit 3 (exit 49 in
  the OpenLDAP dialect), as `Curl_sasl_parse_url_auth_option` does.
- Off Windows (`SaslAuthenticator.WordsGssapiFailuresAsSspi` false), GSSAPI is chosen for a user with a
  non-empty password only when `SaslRequest.RequiredMechanism` is `GSSAPI`. IMAP sets it for `AUTH=GSSAPI`
  alone (`ImapLoginOptions.PrefersGssapiAlone`), POP3 already did, LDAP sets it when `AUTH=GSSAPI` is the
  only mechanism allowed. The Windows (SSPI) build is unchanged. EngineComposition.CreateSaslAuthenticator sets WordsGssapiFailuresAsSspi from the contexts it is given, as it does for Digest, so the conformance runner's hand-built contexts stand for the GSS-API build on Windows too (BL-6779).
- `LdapBindKind` has no `Ntlm`. An auth mask of NTLM alone with credentials binds as the logon user, as
  `ldap_win_bind_auth` does with no method. This amends ADR-1246, whose order Negotiate, NTLM, Digest is now
  Negotiate, Digest.
- Kept: WinLDAP's own fallback. A Negotiate bind whose server offers no SASL mechanism still sends the
  Sicily NTLM bind, because that is WinLDAP, not a curl choice. `Curl.Ntlm` stays for SMB and BL-6744.

## Consequences

BL-6744 turns NTLM back on behind the same seams. Tests pin each library's exit code and the
GSSAPI-with-password rule in `Curl.Authentication.UnitTests`.
