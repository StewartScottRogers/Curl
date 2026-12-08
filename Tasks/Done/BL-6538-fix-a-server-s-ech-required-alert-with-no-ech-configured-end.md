---
id: BL-6538
title: Fix a server's ech_required alert with no ECH configured ending in a null reference in HandBuiltTlsProvider.ReportEchRejection
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests/HandBuiltTlsProviderTests.EchRequiredWithoutEch.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6538 — Fix a server's ech_required alert with no ECH configured ending in a null reference in HandBuiltTlsProvider.ReportEchRejection

## Goal

A server that answers the ClientHello with an ech_required alert when no --ech was given no longer ends the transfer with exit 2 and a null reference message.

## Context

Found while measuring BL-6485 (STD-331): `curl -sS --cacert root.pem https://localhost:<p>/` against a mock that sends the record `15 03 03 00 02 02 79` (fatal alert 121, ech_required) prints `curl: (2) Object reference not set to an instance of an object.`, because `HandBuiltTlsProvider.ReportEchRejection` reads `run.Prepared.Settings.EchConfigs!.SupportedConfig!.PublicName` with no ECH configured. C:WindowsSystem32rl.exe 8.23.0 (Schannel) prints `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.`. Measure the OpenSSL build before pinning its text. `FailedHandshake` also maps the alert to exit 101 for both builds; it should do so only when an ECH offer was made.

## Acceptance criteria

- [x] The repro above exits 35 with the SEC_E_ILLEGAL_MESSAGE line on the Schannel build, and with the OpenSSL build's measured text on the other.
- [x] A focused unit test in `Curl.Networking.UnitTests` pins it, platform-neutral.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: `HandBuiltTlsProvider.FailAsync` treated every ech_required alert (121) as a rejected ECH offer. With no --ech, `ReportEchRejection` dereferenced a null `Settings.EchConfigs` (exit 2, null reference text), and `FailedHandshake` answered exit 101.

Fix: both act only when an ECH offer was made (`Settings.EchConfigs` not null); otherwise the alert is any other fatal alert, exit 35 with the build's existing text. Condition order puts the alert test first so every branch is covered.

Measured with a loopback stand-in sending `15 03 03 00 02 02 79`: curl 8.23.0 Schannel prints `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - ...`; curl 8.18.0 (OpenSSL 3.5.5, WSL) prints `curl: (35) TLS connect error: error:0A000461:SSL routines::reason(1121)`. The fixed Curl (Debug, Windows) prints the Schannel line, exit 35. Test: `HandBuiltTlsProviderTests.EchRequiredWithoutEch.cs`, one row per build, platform-neutral.

Verified: `dotnet build Curl.slnx -warnaserror` clean; whole-solution fast tests all passed on Windows; `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` shows 100/100, 0 failing. Not run: the fixed Curl as an OpenSSL build against the stand-in; Linux and macOS test runs (CI covers them).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: b883ef1c e1717168 efc6e1b7.
- 2026-12-07: Doing -> Done. ech_required with no ECH offered is exit 35 with the build's alert text
