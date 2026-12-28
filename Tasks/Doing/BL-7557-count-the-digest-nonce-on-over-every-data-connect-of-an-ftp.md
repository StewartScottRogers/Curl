---
id: BL-7557
title: Count the Digest nonce on over every data CONNECT of an FTP session
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7557 — Count the Digest nonce on over every data CONNECT of an FTP session

## Goal

Every CONNECT of an FTP session through a proxy with Digest sends the nonce count curl 8.24.0 sends.

## Context

Found by the shift-end review (ADR-0710) of 832c1f30ea...3edc6eb562 on 2026-12-28 (types reviewer), by reading. `ControlProxyAuthorization` keeps the control tunnel's value (nc=1), and each data CONNECT counts on from it, so the second and later ones send nc=00000002 again with the same nonce and cnonce. Reached when the EPSV port's CONNECT fails and PASV follows, and in a libcurl wildcard download. A proxy that checks counts sees a replay. That curl sends nc=3 is assumed, not measured: measure first. A fresh nonce given to one data CONNECT is lost for the next one too.

## Acceptance criteria

- [ ] Both cases of the Context send the same `Proxy-Authorization` headers as curl 8.24.0, measured, or Notes say why there is nothing to change.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 0c6e9e53 40307d67 c271975f efc6e1b7.
