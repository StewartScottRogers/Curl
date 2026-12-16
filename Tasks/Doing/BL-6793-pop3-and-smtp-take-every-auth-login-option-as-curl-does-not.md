---
id: BL-6793
title: POP3 and SMTP take every AUTH= login option as curl does, not only one
priority: Normal
assignee: Claude
pipeline: protocol
depends-on: []
touches: [Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3LoginOptions.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3Login.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/SaslRequest.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/SaslMechanismPreference.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests, Security/Authentication/Curl.Authentication.UnitLibrary/SaslMechanismRanking.cs, Security/Authentication/Curl.Authentication.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed:
---
# BL-6793 — POP3 and SMTP take every AUTH= login option as curl does, not only one

## Goal

`--login-options "AUTH=GSSAPI;AUTH=PLAIN"` (and the URL's `;` options) lets POP3 and SMTP prefer every named mechanism, as curl 8.24.0's `Curl_sasl_parse_url_auth_option` does and IMAP already does, instead of POP3 reading only the last `AUTH=` and SMTP only the first.

## Context

Found in BL-6779 and BL-6743. In curl 8.24.0 `pop3_parse_url_options` and `smtp_parse_url_options` call `Curl_sasl_parse_url_auth_option` for each `AUTH=` value: `*` makes the preferred set the default (every mechanism but EXTERNAL) and stops the first named mechanism clearing it, a mechanism clears the default on its first use then accumulates, and POP3's `+APOP` selects APOP and an empty set. ADR-1643 (GSSAPI is chosen with a password only when it is the one mechanism preferred) depends on the set being right.

## Acceptance criteria

- [ ] A shared `SaslMechanismPreference` in `Curl.Protocol.Abstractions` reads `AUTH=` values as `Curl_sasl_parse_url_auth_option` does, with its own unit tests.
- [ ] POP3 `AUTH=GSSAPI;AUTH=PLAIN` offers both to the authenticator (not only PLAIN), `AUTH=PLAIN;AUTH=GSSAPI` the same, `AUTH=*;AUTH=PLAIN` is as `AUTH=*`, and `AUTH=PLAIN;AUTH=+APOP` stays APOP, each pinned in `Curl.Original.Protocol.Pop3.UnitTests`.
- [ ] SMTP `AUTH=GSSAPI;AUTH=PLAIN` and `AUTH=PLAIN;AUTH=LOGIN` offer every named mechanism (not only the first), pinned in `Curl.Original.Protocol.Smtp.UnitTests`.
- [ ] `SaslMechanismRanking` honours the allowed set in `Curl.Authentication.UnitTests`.
- [ ] `dotnet build` is clean, the fast tests of Pop3, Smtp, Authentication, Abstractions, Console and the Conformance harness pass, and `Measure-CodeQuality.ps1 -Library` is green for each changed library.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 0cbe5e33 570b90d4 038d31f0 89dae5da f1a2a805.
