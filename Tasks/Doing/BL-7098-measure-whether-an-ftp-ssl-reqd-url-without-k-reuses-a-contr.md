---
id: BL-7098
title: Measure whether an ftp:// --ssl-reqd URL without -k reuses a control connection opened with -k
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/OptionGroupConnectionSettings.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7098 — Measure whether an ftp:// --ssl-reqd URL without -k reuses a control connection opened with -k

## Goal

An `ftp://` URL that asks for TLS and a verified certificate never runs on a control connection an earlier `--next` group secured with `-k`, unless curl itself does so.

## Context

Found while working on BL-7062, by reading only; neither Curl nor curl was measured. `OptionGroupConnectionSettings.ComparedFor` leaves the TLS options out of the pool comparison when the target is not opened with TLS, and an `ftp://` target under `--ssl-reqd` is not. FTP keeps the control connection `AUTH` secured (ADR-0861), and `FtpKeptConnection.LoginKeyOf` holds the TLS level but not the TLS options. So `-k --ssl-reqd ftp://h/a --next --ssl-reqd ftp://h/b` may send the second transfer over an unverified connection; the same goes for `--cacert` and `--pinnedpubkey`.

## Acceptance criteria

- [ ] Notes record what curl does for `-k --ssl-reqd ftp://h/a --next --ssl-reqd ftp://h/b` against a self-signed server, measured with `Record-CurlExchange.ps1`.
- [ ] A test through the production composition pins Curl's answer. If curl reuses the unverified connection, an ADR states whether Curl does, and why.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

SMTP, IMAP and POP3 are not affected: they never keep a connection `STARTTLS` secured (pinned by `ReusedStartTlsCertificateCheckTests`).

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: fe86f188 cac6216f efc6e1b7.
