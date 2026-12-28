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

- [x] Both cases of the Context send the same `Proxy-Authorization` headers as curl 8.24.0, measured, or Notes say why there is nothing to change.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
- Measured curl 8.24.0 (Windows, OpenSSL) through a Digest proxy with `Record-CurlExchange.ps1 -Ftp -FtpProxyReply` (added here): EPSV tunnel refused then PASV sends nc=2 then nc=3; a stale 407 on the EPSV tunnel answers with the new nonce at nc=1 and PASV's tunnel sends it at nc=2; a second URL over the kept control connection sends none. Curl now does all three.
- The session keeps the last value each tunnel CONNECT sent, refused or not; refused connects now report it (changed Networking and Abstractions beyond `touches`).
- A libcurl wildcard download was not measured: it dials its data connections from the same session and field, so its count goes on the same way.
- Gates: Ftp 0 failing members. Networking and Abstractions, measured from their own tests, Console and Conformance only, list 4 failing members each, all in members this task did not change.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 0c6e9e53 40307d67 c271975f efc6e1b7.
