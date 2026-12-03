---
id: BL-6254
title: Close GF-0101: Upstream curl 8.23.0 changed protocols items
priority: Low
assignee: Claude
pipeline: protocol
depends-on: []
touches: []
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6254 — Close GF-0101: Upstream curl 8.23.0 changed protocols items

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0101 (Upstream curl 8.23.0 changed protocols items), so a later gap analysis measures each of `protocols:smb`, `protocols:smbs` as `match`.

## Context

- Finding: GF-0101, filed by the gap analysis office (ADR-0433).
- Area: protocols. Severity: Low. Introduced in: 8.23.0.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `protocols:smb`, `protocols:smbs`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/_PROTOCOLS.md` in the curl 8.23.0 release tarball.
- Touches: none. The finding named no Curl project outside the office, so this task has no touches and runs alone.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

- protocols:smb: removed in 8.23.0.

- protocols:smbs: removed in 8.23.0.

Suggestion, copied from the finding:

Bring these items to Curl when the target moves to 8.23.0.

## Acceptance criteria

- [x] `protocols:smb`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `protocols:smbs`: Curl answers what curl 8.23.0 answers, as the Evidence above shows, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

The change landed in BL-6189 (982b72d5d9, ADR-1528): CommandLineProtocolSet.DroppedSchemes removes smb and smbs. Measured on 2026-12-03 with the built curl.exe, with and without CURL_EXTENSIONS=0, `-V` prints:

`Protocols: dict file ftp ftps gopher gophers http https imap imaps ipfs ipns ldap ldaps mqtt mqtts pop3 pop3s rtsp scp sftp smtp smtps telnet tftp ws wss`

Pinned by CurlVersionTextTests.Lines_AnyPlatform_ProtocolsLineListsNeitherSmbNorSmbs and Smb823ProtoTests in Curl.Cli.UnitTests (4612 passed). No option added or changed, so --ai-help is unchanged. No code changed in this task.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 396dfd9e 90046669 1fd5de8c 28346828.
- 2026-12-03: Doing -> Done. Landed in BL-6189; verified
