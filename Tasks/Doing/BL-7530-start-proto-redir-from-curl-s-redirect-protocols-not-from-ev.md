---
id: BL-7530
title: Start --proto-redir from curl's redirect protocols, not from every protocol
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineProtocolSet.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptionTable.cs, CommandLine/Cli/Curl.Cli.UnitTests]
requirement: none
created: 2026-12-28
completed:
---
# BL-7530 — Start --proto-redir from curl's redirect protocols, not from every protocol

## Goal

--proto-redir with a `+` or `-` item changes curl's default redirect protocols (http, https, ftp, ftps), as curl 8.24.0 does, and not every protocol.

## Context

Found in BL-7503 (2026-12-27) with `--libcurl -`: for `--proto-redir -ftp` curl 8.24.0 writes `CURLOPT_REDIR_PROTOCOLS_STR, "ftps,http,https"`, and Curl writes every other protocol, scp and file among them, so `-L` may follow a redirect curl refuses (read from the code, redirect not measured). `CommandLineProtocolSet.Read` starts both options from the same set.

## Acceptance criteria

- [ ] `--proto-redir -ftp`, `+scp` and `-all,+http` allow what curl 8.24.0 allows, measured.
- [ ] A redirect to a protocol outside that set is refused with curl's exit code and message.
- [ ] A focused unit test in `Curl.Cli.UnitTests` pins it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: dfae3dcf c24d14f5 4063e1ab c271975f 5b435bc9.
