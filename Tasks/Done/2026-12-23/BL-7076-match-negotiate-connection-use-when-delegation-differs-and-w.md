---
id: BL-7076
title: Match Negotiate connection use when --delegation differs and when a 401 carries the final token
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NegotiatePersistence.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7076 — Match Negotiate connection use when --delegation differs and when a 401 carries the final token

## Goal

Curl opens and closes Negotiate connections exactly when curl 8.24.0 does.

## Context

Measured on Linux while fixing BL-6976 (ADR-1677): curl opens a new connection when `--delegation` differs, Curl reuses the old one; and curl closes the connection when a 401 carries the final token, Curl leaves it open, so upstream case 4702 still fails.

## Acceptance criteria

- [x] A second request with another `--delegation` opens a new connection.
- [x] A 401 carrying the final token closes the connection, and upstream case 4702 passes and is listed in `PassingUpstreamCases.txt`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
- 2026-12-22 (lane 3): fixed in `fix(auth,engine): BL-7076`, ADR-1757. Causes: the pool did not compare `--delegation`; a step that made no token did not fail the exchange, and without `-u` the `401`'s token was never read. `--delegation` rule measured on the official curl 8.24.0 Windows build (`1/1/` against `1/0/`); the final-token rule read from the 8.24.0 source and passes upstream case 4702. `touches` widened to `NegotiateHttpAuthenticator.cs`, `RankedHttpAuthenticator.cs`, `OptionGroupConnectionSettings.cs`, `EngineComposition.Connectors.cs` and `PassingUpstreamCases.txt`. Build of `Curl.Console` with `-warnaserror` clean; every test project reaching Authentication and Engine passed (Measure-CodeQuality's run); both libraries inside the four gates. Not measured: curl's SSPI build on a `401` with the final token (needs a Kerberos realm). Not run: Linux (CI).

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: b545a866 eaa99b3e c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51272434169 passed on Windows, Linux and quality; macOS tests are skipped
