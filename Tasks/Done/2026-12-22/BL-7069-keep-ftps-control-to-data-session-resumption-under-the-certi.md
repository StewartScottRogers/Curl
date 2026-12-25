---
id: BL-7069
title: Keep FTPS control-to-data session resumption under the certificate-check extensions
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlComposition.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7069 — Keep FTPS control-to-data session resumption under the certificate-check extensions

## Goal

An FTPS transfer with `--dane`, `--require-sct` or `--mldsa-verify` works against a server that requires the data connection to reuse the control connection's TLS session.

## Context

A regression from BL-6982, found by its review and confirmed in the code: `CurlComposition.TlsOptionsUnderChecks` turns the session cache off for the whole option group, so the FTP data connection no longer offers the control connection's session. vsftpd's default `require_ssl_reuse=YES` (ADR-1468) then refuses it. On Windows the same option also moves the group to the hand-built client. A resumed data connection can stand on the control connection's checked chain; a session loaded from `--ssl-sessions` cannot. The review also found the tests miss the production wiring: undoing the calls to `TlsOptionsUnderChecks`, or the checking connector, would leave them green.

## Acceptance criteria

- [x] A test shows the FTPS data connection offers the control connection's session while a check is active, and that a control connection which failed its check never gets that far.
- [x] A session from `--ssl-sessions` or another transfer still never skips a check.
- [x] A test fails if the console's composition stops applying `TlsOptionsUnderChecks` or the checking connector.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `TlsOptionsUnderChecks` turned the session cache off, so no session was offered at all. ADR-1690: only the control connection's own session is offered to its data connections, and a resumed handshake reports, and is checked on, the control connection's chain. The check also gets the control connection's port; before, `--dane` had none for a data connection.
- Real server, Windows, vsftpd 3.0.3 with `require_ssl_reuse=YES`, `--require-sct`: explicit, explicit at TLS 1.2, upload, two URLs, implicit and implicit at TLS 1.2 all exit 0; with the old behaviour put back, explicit and implicit both exit 18. A server without SCTs exits 60. `--no-sessionid` exits 18.
- Session tests: `HandBuiltTlsProviderTests.FtpControlSessionOnly.cs`. Refused control or data connection: `FtpsCertificateCheckTests`.
- Wiring tests (`CertificateCheckWiringTests`, `CurlCertificateCheckIntegrationTests`): undoing the `TlsOptionsUnderChecks` calls, the checking connector, or the checking connector lent to transfer hooks each made them fail.
- Quality: a full `Measure-CodeQuality.ps1 -Library` run over Curl.Networking, Curl.Engine, Curl.Extension.Abstractions, Curl.Api.UnitLibrary and Curl.Console, with every test project that reaches them: no failing member, 100% line and branch.
- Not run against a real server: active mode (vsftpd refuses `PORT` through Docker's address translation, for curl 8.24.0 too), `--dane` and `--mldsa-verify` over FTPS, and Linux.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: eb2ef07b fe9ad901 cc4a0425 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51099543565 (40e81d530a) passed build, fast tests and quality on Windows and the build and tests on Linux. GitHub had no macOS runner, so macOS is not yet run.
