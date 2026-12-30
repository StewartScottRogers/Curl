---
id: BL-7618
title: Say under -v which Windows TLS setting could not be read
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/WindowsTlsPolicy.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.AnchorRevocation.cs, Transfer/Networking/Curl.Networking.UnitTests, Documentation/Planning/Decisions/ADR-2042-the-hand-built-tls-client-follows-the-tls-settings-an-administrator-set-in-windows.md]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7618 — Say under -v which Windows TLS setting could not be read

## Goal

When a Windows TLS setting cannot be read, the diagnostic log names it.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. A SCHANNEL registry value that cannot be read counts as "allows nothing" (ADR-2042). That is the safe choice, but the user sees only `SEC_E_ALGORITHM_MISMATCH` or a narrower offer and cannot find the cause.

## Acceptance criteria

- [x] Curl's own diagnostic log names the setting and the reason; `-v` stays as curl's output.
- [x] A unit test pins it with a reader that throws. No registry value of a computer is changed.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit: `feat(networking): BL-7618 ...`.

`--log-level warning` now writes, for each handshake of the hand-built client, one line per setting:
`Windows TLS setting could not be read, so nothing of its kind is allowed: HKEY_LOCAL_MACHINE\<key>\<name>: <reason>`. `-v` is unchanged, against the title but as
the first criterion asks. What the setting allows has not changed: still nothing. `RevocationDiagnosticLog` is now `DiagnosticLog`, because it carries more than revocation.

**Tests.** A reader that throws; no registry value was read for them or changed. They cover the setting named once, the hand-built provider, the way through
`SslStreamTlsProvider` that a client certificate takes, a log below `warning`, the OpenSSL build, and that no `-v` line appears.
The line was not seen in the built program, because that needs a setting this computer refuses to read.

**Other callers.** `SslStream`'s own handshakes write nothing, because Windows applies the settings there itself. A handshake without a log writes nothing: the overloads
that take none, and an FTP data connection that resumes its control connection's session. QUIC does not use this policy record. A value of an unexpected type also allows nothing and is not named.

**Checks.** As in BL-7607: build 0 warnings, 72,803 fast tests, no changed member outside a gate.

**GitHub check.** The whole CI run passed (run 52663139811) for these commits rebased onto BL-7623. They were then rebased onto BL-7622, which changes no Networking file; Curl.Networking was rebuilt and retested here before the push.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: e17a62e5 2c7da3dc c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52667463751 passed
