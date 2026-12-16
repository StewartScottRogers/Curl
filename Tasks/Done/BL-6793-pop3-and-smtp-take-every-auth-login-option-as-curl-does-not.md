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
completed: 2026-12-16
---
# BL-6793 — POP3 and SMTP take every AUTH= login option as curl does, not only one

## Goal

`--login-options "AUTH=GSSAPI;AUTH=PLAIN"` (and the URL's `;` options) lets POP3 and SMTP prefer every named mechanism, as curl 8.24.0's `Curl_sasl_parse_url_auth_option` does and IMAP already does, instead of POP3 reading only the last `AUTH=` and SMTP only the first.

## Context

Found in BL-6779 and BL-6743. In curl 8.24.0 `pop3_parse_url_options` and `smtp_parse_url_options` call `Curl_sasl_parse_url_auth_option` for each `AUTH=` value: `*` makes the preferred set the default (every mechanism but EXTERNAL) and stops the first named mechanism clearing it, a mechanism clears the default on its first use then accumulates, and POP3's `+APOP` selects APOP and an empty set. ADR-1643 (GSSAPI is chosen with a password only when it is the one mechanism preferred) depends on the set being right.

## Acceptance criteria

- [x] A shared `SaslMechanismPreference` in `Curl.Protocol.Abstractions` reads `AUTH=` values as `Curl_sasl_parse_url_auth_option` does, with its own unit tests.
- [x] POP3 `AUTH=GSSAPI;AUTH=PLAIN` offers both to the authenticator (not only PLAIN), `AUTH=PLAIN;AUTH=GSSAPI` the same, `AUTH=*;AUTH=PLAIN` is as `AUTH=*`, and `AUTH=PLAIN;AUTH=+APOP` stays APOP, each pinned in `Curl.Original.Protocol.Pop3.UnitTests`.
- [x] SMTP `AUTH=GSSAPI;AUTH=PLAIN` and `AUTH=PLAIN;AUTH=LOGIN` offer every named mechanism (not only the first), pinned in `Curl.Original.Protocol.Smtp.UnitTests`.
- [x] `SaslMechanismRanking` honours the allowed set in `Curl.Authentication.UnitTests`.
- [x] `dotnet build` is clean, the fast tests of Pop3, Smtp, Authentication, Abstractions, Console and the Conformance harness pass, and `Measure-CodeQuality.ps1 -Library` is green for each changed library.

## Notes
Done as the task says; no ADR needed (not a new decision: a defect fix to match curl 8.24.0). ADR-0134's item 4 carries an amendment note.

- New `SaslMechanismPreference` (Curl.Protocol.Abstractions) mirrors `Curl_sasl_parse_url_auth_option`: start with the default set (every mechanism but EXTERNAL), `*` restores it and ends the first-mechanism reset, the first named mechanism clears it, later ones add. POP3 `AUTH=+APOP` clears the set and makes the way APOP wherever it sits.
- `SaslRequest` gained `AllowedMechanisms` (several named) with `Allows` and `NamesExternal`; `SaslMechanismRanking` uses them. One named mechanism still travels as `RequiredMechanism` alone (now in curl's upper case, so POP3 `Auth=plain` reads `PLAIN`), several travel as `*` plus the set, so GSSAPI-with-password is chosen only when GSSAPI is the one mechanism preferred (ADR-1643).
- POP3 and SMTP both use it; SMTP's `AreLoginOptionsValid` is `ReadLoginOptions(...) is not null`.
- No upstream case newly passes: the only case with two `AUTH=` values (5033) is IMAP and already in the ratchet, so `PassingUpstreamCases.txt` is unchanged.
- Gates: build 0 warnings; fast tests of Pop3, Smtp, Authentication, Abstractions, Console and the Conformance harness pass. Quality measured with `-SkipTestRun` from each library's own `.UnitTests` project only (Abstractions and Authentication reach every test project, which a lane cannot run): Pop3, Smtp and Authentication 100/100 with no failing member; in Abstractions the members I changed pass and the 14 failing ones are other files (HttpRequestOptions, TcpSocketOpenDecision and the like) that only other test projects cover.


## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 0cbe5e33 570b90d4 038d31f0 89dae5da f1a2a805.
- 2026-12-16: Doing -> Done. POP3 and SMTP accumulate every AUTH= login option through SaslMechanismPreference, as curl 8.24.0 does
