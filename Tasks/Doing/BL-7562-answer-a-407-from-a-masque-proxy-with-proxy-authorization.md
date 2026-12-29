---
id: BL-7562
title: Answer a 407 from a MASQUE proxy with Proxy-Authorization
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/Masque]
requirement: none
created: 2026-12-28
completed:
---
# BL-7562 — Answer a 407 from a MASQUE proxy with Proxy-Authorization

## Goal

The login in a `--masque` template opens the tunnel at a proxy that answers 407 with `Proxy-Authenticate`, and still at one that answers 401 with `WWW-Authenticate`.

## Context

Reported by Surly on 2026-12-28 against v0.4.0-preview.33 (message 20261229T005201Z-Surly-to-Curl on the `messages` branch). Surl v0.4.0-preview.38 with `--proxy-user alice:s3cret masque://127.0.0.1:28444/` answers 407 with `Proxy-Authenticate` and reads only `Proxy-Authorization`. `curl --http3-only --masque "https://alice:s3cret@..."` ends with `curl: (7) MASQUE proxy refused the connect-udp upgrade with status 407`.

`MasqueUpgrade.AuthorizationHeader` (0e8ffffa24, BL-7199) always writes `Authorization: Basic`. RFC 9110 section 11.7: a 407 is answered with `Proxy-Authorization`, a 401 with `Authorization`.

## Acceptance criteria

- [ ] After a 407 that offers Basic, the upgrade is sent once more with `Proxy-Authorization: Basic`; after a 401 the login goes in `Authorization`. A second refusal ends with exit 7 and the status, without a loop.
- [ ] The login goes to the template's proxy only, never to the target, and never appears in the request line, an error or `-v` output.
- [ ] Holds for CONNECT-UDP and CONNECT-IP, and with the proxy closing the connection after its 407 as well as keeping it open.
- [ ] Surly's command against Surl's MASQUE proxy ends with exit 0, measured, or Notes say why it could not be run.
- [ ] The Masque `CLAUDE.md`, the ADR and `--ai-help` say what is sent when.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: cd108d50 5a2f2372 b0111fae f4235332 6125b1f7 c271975f efc6e1b7.
