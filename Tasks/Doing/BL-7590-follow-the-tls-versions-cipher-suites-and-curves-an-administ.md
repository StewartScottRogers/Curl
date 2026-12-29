---
id: BL-7590
title: Follow the TLS versions, cipher suites and curves an administrator set in Windows on the hand-built client
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/WindowsTlsPolicy.cs, Transfer/Networking/Curl.Networking.UnitLibrary/WindowsTlsOffer.cs, Transfer/Networking/Curl.Networking.UnitLibrary/IWindowsTlsSettingsReader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/WindowsRegistryTlsSettingsReader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientSettings.cs, Security/Tls/Curl.Tls.UnitLibrary/TlsCertificatePublicKey.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Transports.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineDialing.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7590 — Follow the TLS versions, cipher suites and curves an administrator set in Windows on the hand-built client

## Goal

On Windows, a transfer on Curl's hand-built TLS client uses only the TLS versions, cipher suites and curves that Windows' own settings allow, as one on `SslStream` and curl's Schannel build does.

## Context

Found by lane 6 in BL-7586, by reading the code. `--cacert` without `--ssl-no-revoke` and some other options already run on the hand-built client, which does not read the registry or group policy settings for Schannel, so a TLS version or cipher suite that an administrator turned off is still offered. BL-7586 moves every `--cert` transfer from a file there and waits for this task.

## Acceptance criteria

- [x] Notes list which Windows settings Schannel honours for a client, with their source, and which of them Curl follows.
- [x] The settings are read behind an interface, read-only; unit tests pin a turned off version, a turned off suite, a turned off curve and no settings at all.
- [x] An Integration test reads the real settings on Windows without changing them.
- [x] What happens when a setting cannot be read, or nothing is left in common with the server, is in an ADR.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

ADR-2037 has the table of settings Schannel honours for a client, each with its source, and the decisions. Curl follows the versions
(`Enabled`, `DisabledByDefault`, the MDM lowest version), the suite, group and signature algorithm lists (group policy, MDM, local), the
keys that turn a single algorithm off, the FIPS mode and the shortest RSA key of an RSA key exchange. It does not follow
`ClientCacheTime`, `MessageLimitClient` and the Diffie-Hellman minimum, which turn nothing off that Curl offers.

Read on the development computer (Windows 11 build 26300), nothing changed: no version key, no policy list, the default lists. There the
hand-built ClientHello has the same suites, groups, signature algorithms and versions, in the same order, as the one `SslStream` sends.

Measured without changing a setting: Schannel's status when the caller itself leaves nothing over, `SEC_E_ALGORITHM_MISMATCH` from
`AcquireCredentialsHandle` when no version is left and from the first `InitializeSecurityContext` when no key exchange is.

**Not measured**, because each needs a change to the computer: Schannel's behaviour with a setting in force, so the reading of the settings
rests on the documentation and on Windows' own policy definitions; and curl's text for an RSA key that is too short.

Checks before the last rebase: build without warnings, 72,594 fast tests passed, 25 Integration tests of `Curl.Networking` passed and 2
skipped. No member of a changed file is outside a gate; the other misses in the two libraries were there before. With the hand-built client
told nothing of the settings, 24 tests fail, and the run then stops after 5 minutes: a test with nothing left to offer waits for an answer to
a ClientHello that should not have been sent. 11 tests had no result in that run.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: fd851444 53287cc8 06bab55c 010f0c10 c271975f efc6e1b7.
