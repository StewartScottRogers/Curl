---
id: BL-7590
title: Follow the TLS versions, cipher suites and curves an administrator set in Windows on the hand-built client
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary, Transfer/Networking/Curl.Networking.UnitLibrary]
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

- [ ] Notes list which Windows settings Schannel honours for a client, with their source, and which of them Curl follows.
- [ ] The settings are read behind an interface, read-only; unit tests pin a turned off version, a turned off suite, a turned off curve and no settings at all.
- [ ] An Integration test reads the real settings on Windows without changing them.
- [ ] What happens when a setting cannot be read, or nothing is left in common with the server, is in an ADR.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: fd851444 53287cc8 06bab55c 010f0c10 c271975f efc6e1b7.
