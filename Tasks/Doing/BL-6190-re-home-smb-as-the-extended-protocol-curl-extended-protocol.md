---
id: BL-6190
title: Re-home SMB as the extended protocol Curl.Extended.Protocol.Smb
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6189]
touches: [Curl.Original.Protocol.Smb.UnitLibrary, Curl.Original.Protocol.Smb.UnitTests, Curl.Extended.Protocol.Smb.UnitLibrary, Curl.Extended.Protocol.Smb.UnitTests, Curl.Extension.Composition.UnitLibrary/ExtensionCatalogue.cs, Curl.slnx, Documentation/Protocols.md, README.md]
requirement: none
created: 2026-12-02
completed:
---
# BL-6190 — Re-home SMB as the extended protocol Curl.Extended.Protocol.Smb

## Goal

`smb://` and `smbs://` work again by default as an extension, `Curl.Extended.Protocol.Smb`, while
curl's own protocol set and `CURL_EXTENSIONS=0` stay as curl 8.23.0 has them.

## Context

This is ADR-1528 decision 2, under the extension rules of ADR-0999 and ADR-1177 (root
`CLAUDE.md`, "Extensions"). After BL-6189, nothing registers the SMB handler. This task moves the
library to where extensions live:

- Rename `Curl.Original.Protocol.Smb.UnitLibrary` and `.UnitTests` to `Curl.Extended.Protocol.Smb.UnitLibrary`
  and `.UnitTests`, with namespaces to match.
- Register the scheme with one line in `Curl.Extension.Composition.UnitLibrary/ExtensionCatalogue.cs`.
- Replace the two old `Curl.slnx` entries with the single-line
  `<Folder Name="/Extended/Protocols/Smb/">` under the Extended marker.
- Move its row in `Documentation/Protocols.md` to the extended protocols.
- Move `smb`/`smbs` in the root `README.md` Protocols section to the extensions.

An extension references `Curl.Protocol.Abstractions` and the shared layers only, never a
`Curl.Original.Protocol.*` library. `VerifyExtensionIsolation` fails the build otherwise, so
fix any reference the SMB library has to one. It is tested against MS-SMB2, not against curl, and the
four quality gates apply to it as before.

## Acceptance criteria

- [ ] `Curl.Extended.Protocol.Smb.UnitLibrary` and `Curl.Extended.Protocol.Smb.UnitTests` exist, and no `Curl.Original.Protocol.Smb.*` folder or project remains.
- [ ] `ExtensionCatalogue.cs` registers `smb` and `smbs` with one line, and a default `curl smb://...` transfer reaches the SMB handler, pinned in `Curl.Extended.Protocol.Smb.UnitTests`.
- [ ] BL-6189's `CURL_EXTENSIONS=0` tests still pass, and `curl -V` still lists neither scheme.
- [ ] `Documentation/Protocols.md` and the root `README.md` list SMB as an extended protocol.
- [ ] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: b2c93692 a1ae20c2 a6b989b9 2a73b279 21efa0b3.
