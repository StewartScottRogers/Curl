---
id: BL-7163
title: Fix fitness finding EXT-282: `curl -T tags.xml "az://…/blob?comp=tags"` replaces the blob with the tags document on Azurite, exit 0
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureBlobOperations.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7163 — Fix fitness finding EXT-282: `curl -T tags.xml "az://…/blob?comp=tags"` replaces the blob with the tags document on Azurite, exit 0

## Goal

Finding EXT-282 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-282 [High] (new): `curl -T tags.xml "az://…/blob?comp=tags"` replaces the blob with the tags document on Azurite, exit 0

- **Severity / confidence:** High (data loss with exit 0). Confirmed on Azurite, Microsoft's emulator; Windows several times, Linux once. **Real Azure was not tested.** A second emulator, floci-az 0.17.0, routes on the query and does not overwrite the blob. If real Azure behaves like floci-az, Medium fits better.
- **Area:** az, uploads below 8 MiB. A gap in BL-7079 / ADR-1700.
- **Set-up:** `mcr.microsoft.com/azure-storage/azurite:3.38.0` with `--cert`/`--key` on P, container `ctr`, blob `k` = `ORIGINAL`, `KEY` = Azurite's published development key. `tags.xml` = `<?xml version="1.0" encoding="utf-8"?><Tags><TagSet><Tag><Key>a</Key><Value>b</Value></Tag></TagSet></Tags>`
- **Repro:**
  - `curl -k -u devstoreaccount1:KEY -T tags.xml "az://127.0.0.1:P/devstoreaccount1/ctr/k?comp=tags"`
  - `curl -k -u devstoreaccount1:KEY az://127.0.0.1:P/devstoreaccount1/ctr/k`
- **Expected:** ADR-1700's title says such an upload "never writes the object". It assumes the service applies the query to the sub-resource, and records that nothing was sent to Azure or an emulator.
- **Actual:** exit 0. The blob now holds the XML and the tag set is empty. These queries also overwrote it: `comp=metadata`, `properties`, `tier`, `snapshot`, `lease`, `page`, `undelete`, `expiry`, `legalhold`, `immutabilityPolicies`, and `restype=container`.
- **Control:** an independent client sending the same PUT without `x-ms-blob-type` gets 204, the tags are set and the blob is intact. Adding `x-ms-blob-type: BlockBlob` gives 201 and overwrites the blob. The port always sends that header.
- **Likely source:** `AzureBlobOperations.UploadAsync`: the small-upload branch adds `x-ms-blob-type` whatever the query is, and `RefuseBlocksForSelector` runs only for block uploads.
- **Acceptance:** after the repro, `k` is still `ORIGINAL`, and either `?comp=tags` returns the tag or the upload exits 4. The same holds for the other selectors above.
- **Second check by the orchestrator:** reproduced twice on Windows against Azurite over TLS; an independent client setting the same tags left the blob intact.

## Acceptance criteria

- [x] EXT-282's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit d9d1f66f73 (ADR-1799). Cause: Put Blob with `x-ms-blob-type` writes the blob whatever `comp` says; `-X DELETE` with `?comp=` or `?restype=` also deleted it on Azurite. Both are refused with exit 4. Checked end to end against Azurite 3.38.0 over TLS; real Azure not tried. Follow-ups BL-7226 (s3, measured on MinIO) and BL-7227 (gs, read only).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 2f77892d be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51432050511 passed
