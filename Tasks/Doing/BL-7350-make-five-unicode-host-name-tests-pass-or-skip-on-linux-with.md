---
id: BL-7350
title: Make five Unicode host name tests pass or skip on Linux without a UTF-8 locale
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-24
completed:
---
# BL-7350 — Make five Unicode host name tests pass or skip on Linux without a UTF-8 locale

## Goal

The Networking unit tests pass on Linux without a UTF-8 locale, or say why a test does not run there.

## Context

Measured by session lane 6 on 2026-12-24 in `mcr.microsoft.com/dotnet/sdk:10.0`, commit a9b7f1a70a. With `LANG=C.UTF-8` no Networking unit test fails.
With no locale set, these five do:

- `Map_WithPunycodeEntryHostAndUnicodeRequestHost_SendsTheConnectionToTheDestination`
- `Map_WithPunycodeEntryAndUnicodeUrlTypedHost_SendsTheConnectionToTheDestination`
- `HostMatchesOn_OnWindowsWithTheTextAsTyped_MatchesInAsciiCase`
- `ConnectAsync_ThroughASocks5ProxyTypedInUnicode_NamesItsPunycodeForm`
- `ConnectAsync_ToAForwardProxyTypedInUnicode_NamesItsPunycodeForm`

Each expects a host name typed in Unicode to be converted to Punycode, and it stays as typed: `Could not resolve proxy:` names the Unicode name, not
`xn--bcher-kva.example`. curl converts a host name by the locale too, so the product may be right (BL-2962); what curl 8.24.0 does here was not measured.

## Acceptance criteria

- [ ] What curl 8.24.0 does with a Unicode host name without a UTF-8 locale is measured and written in the Notes.
- [ ] Without a UTF-8 locale on Linux the five tests pass, or are skipped with a message that names the locale. With one they still run and pass.
- [ ] If the product differs from curl there, it is fixed or has a task of its own.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: f48df103 9823007c 454396a6.
