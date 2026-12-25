---
id: BL-7097
title: Give --dane the port of an ldap:// StartTLS connection
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapStartTls.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/LdapStartTlsOpenLdapMeasuredTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/KeptOpenConnection.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/KeptOpenConnectionTests.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckHooks.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitTests/Certificates/CertificateCheckHooksTests.cs, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7097 — Give --dane the port of an ldap:// StartTLS connection

## Goal

`--dane` can check an `ldap://` connection secured with StartTLS on its real port instead of refusing it as unknown.

## Context

Found while working on BL-7062, by reading only; not measured. `LdapStartTls.HandshakeAsync` gives the TLS provider a new `KeptOpenConnection` around the plaintext connection. The checks look the port up by connection (`CertificateCheckHooks.PortOf`, ADR-1141), so they find none, and `DaneCheckHook` refuses with "the port of the connection ... is unknown". It fails closed, so this is a feature that does not work, not a skipped check.

## Acceptance criteria

- [x] A test shows a check on an `ldap://` `--ssl-reqd` transfer being given the URL's port, or Notes show it already is.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced by test: a check on a kept-open view of a checked connection was given no port (`TlsProviderOver_UpgradingAKeptOpenViewOfAConnectionTheCheckingConnectorOpened_GivesTheCheckThatConnectsPort`, seen failing). `ExecuteAsync_SslReqd_GivesTheProviderAKeptOpenViewOfTheConnectorsConnection` shows `ldap` hands the provider that view of the connector's connection.
- Fix: `KeptOpenConnection` moved to `Curl.Protocol.Abstractions`; `CertificateCheckHooks.PortOf` looks through it (ADR-1751). Commit: fix(ldap): BL-7097.
- Gates: changed members at 100% lines and branches, complexity at most 4, measured with the coverage collector over the three changed libraries' own test projects. `Measure-CodeQuality.ps1 -Library` was stopped: it runs every test project that reaches these libraries, over 25 minutes.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 29657448 efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
