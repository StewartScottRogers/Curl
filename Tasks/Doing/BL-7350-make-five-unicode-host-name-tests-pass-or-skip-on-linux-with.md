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
- [x] Without a UTF-8 locale on Linux the five tests pass, or are skipped with a message that names the locale. With one they still run and pass.
- [x] If the product differs from curl there, it is fixed or has a task of its own.

## Notes

Session lane 2, 2026-12-25.
- Criterion 1 is left open: curl 8.24.0 was not measured. curl.se publishes no Linux build of it, and lanes install nothing. Measured instead: Ubuntu's curl 8.18.0 (libidn2 2.3.8), `--resolve` answering both spellings with loopback:

| Command | no locale | `LANG=C.UTF-8` |
|---|---|---|
| `http://bücher.example:18111/` | exit 3, URL using bad/illegal format | exit 7, connects to `xn--bcher-kva.example` |
| `-x http://bücher.example:18111` | exit 3, the same | exit 7, `via xn--bcher-kva.example` |
| `-x socks5h://bücher.example:18111` | exit 3, the same | exit 7, `via xn--bcher-kva.example` |
| `--connect-to xn--bcher-kva.example:18111:... http://bücher.example:18111/` | exit 3, the same | exit 7, connects to the `--connect-to` destination |

- The built Curl for linux-x64, same commands, no locale: URL and `--connect-to` exit 3 as curl; both proxy forms exit 2, `curl rejects the URL`. Filed as BL-7387.
- The five tests now call `Utf8Locale.RequireToConvertUnicodeHostNames`. Curl.Networking.UnitTests on Linux: no locale 7608 passed, 81 skipped, 0 failed, the five skipped with `The locale 'C' is not UTF-8, ...`; `LANG=C.UTF-8` 7613 passed, 76 skipped, 0 failed, the five run. Windows 7650 passed, 39 skipped.

- Lane 7 saw the same five tests fail in `mcr.microsoft.com/dotnet/sdk:10.0` while doing BL-7296 and filed them as BL-7386, since removed as this same fault: the container sets no locale, so the cause is not the image's ICU.

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: f48df103 9823007c 454396a6.
