# ADR-1799 — `az://` refuses a sub-resource query on every upload and on `-X DELETE`

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7163
- Amends ADR-1700 and ADR-1324.
- Decided by Claude under Stewart's delegation.

## Context

ADR-1700 sent an upload smaller than a block as one Put Blob carrying the URL's query, assuming the service applies it to the
sub-resource named. Put Blob carries `x-ms-blob-type: BlockBlob`, and Azurite 3.38.0 then writes the blob whatever `comp` says,
so `curl -T tags.xml ".../blob?comp=tags"` replaced the blob with the tags document (fitness finding EXT-282). BL-7163 also
measured Azurite deleting the blob on `DELETE` with `comp=tags`, `metadata`, `properties`, `lease`, `snapshot`, `legalhold`,
`block`, `page`, `tier` and with `restype=container` or `account`. Real Azure was not tried.

## Decision

- A `-T` upload to `az://` whose query names `comp`, `restype`, `snapshot` or `versionid` is refused with exit 4 before any
  connection, at every size.
- `-X DELETE` whose query names `comp` or `restype` is refused the same way. `snapshot` and `versionid` still go: they name
  what Delete Blob then deletes.

Leaving `x-ms-blob-type` out for a `comp` upload would keep tag uploads working, but each operation reads other headers, and
sending Set Blob Metadata or Set Blob Properties without them clears them. A refusal can destroy nothing.

## Consequences

`az://` cannot set tags, metadata or properties, or stage a block, with `-T`. A SAS token's parameters are none of the four
names, so it is sent as before. `AzureStorageUploadQueryTests` pins it.
