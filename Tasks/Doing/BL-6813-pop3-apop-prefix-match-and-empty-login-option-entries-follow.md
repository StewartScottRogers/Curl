---
id: BL-6813
title: POP3 +APOP prefix match and empty login-option entries follow curl 8.24.0
priority: Normal
assignee: Claude
pipeline: protocol
depends-on: []
touches: [Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3LoginOptions.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests/Pop3LoginOptionsTests.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/SaslMechanismPreference.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/SaslMechanismPreferenceTests.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/ImapLoginOptionsTests.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6813 — POP3 +APOP prefix match and empty login-option entries follow curl 8.24.0

## Goal

POP3 selects APOP for any case-insensitive prefix of `+APOP` (and an empty `AUTH=`), and POP3 and SMTP reject an empty login-option entry other than one trailing `;`, as curl 8.24.0 does.

## Context

In curl 8.24.0 `pop3_parse_url_options` sets APOP only when `Curl_sasl_parse_url_auth_option` failed and `curl_strnequal(value, "+APOP", len)` holds, a prefix match by the value length, so `AUTH=+`, `AUTH=+AP` and an empty `AUTH=` select APOP and `AUTH=+APOPX` is rejected. The option scan of POP3, SMTP and IMAP runs the key through `;` up to `=`, so an empty entry anywhere but one trailing `;` makes a key such as `;AUTH` and is CURLE_URL_MALFORMAT (exit 3). IMAP already rejects them. Follow-up of BL-6793.

## Acceptance criteria

- [ ] POP3 `AUTH=+`, `AUTH=+A`, `AUTH=+AP`, `AUTH=+APO` and an empty `AUTH=` select APOP and `AUTH=+APOPX` is exit 3, pinned in `Pop3LoginOptionsTests`.
- [ ] POP3 and SMTP reject `;AUTH=PLAIN` and `AUTH=PLAIN;;AUTH=LOGIN` and accept one trailing `;`, pinned in each library's tests; IMAP's same behaviour is pinned in `ImapLoginOptionsTests`.
- [ ] `dotnet build` is clean, the fast tests of Pop3, Smtp, Imap, Abstractions, Authentication and Console pass, and `Measure-CodeQuality.ps1 -Library` is green for each changed library.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 848a694b 0a0f4302 820fa012.
