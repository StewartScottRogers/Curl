# ADR-1700: An `az://` or `abfs://` upload whose query selects a sub-resource never writes the object

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7079
- Decided by Claude under Stewart's delegation.
- The Azure form of ADR-1687.

## Context

The URL's query is sent with every request. An `az://` upload of a block (8 MiB) or more sent `comp=tags` beside its
own `comp=block` and `comp=blocklist`, and every `abfs://` upload sent it on the Path Create that truncates the file, so
a sub-resource upload could overwrite the object. Both were seen in the requests the library records; no request was
sent to Azure or an emulator. The query also carries a SAS token, so, unlike S3, not every query can be refused.

## Decision

Azure's REST APIs choose what a request acts on with a few parameters, none of which a SAS token uses:

- `az://` below the block size is unchanged: one Put Blob carrying the query, which the service applies to the
  sub-resource named.
- `az://` at or above it is refused with exit 4 before any connection when the query names `comp`, `restype`,
  `snapshot` or `versionid`.
- `abfs://` and `abfss://` are refused with exit 4 at any size when the query names `comp`, `restype`, `action`,
  `resource`, `snapshot` or `versionid`, since an upload there is always a create, appends and a flush.

Names are compared without case, after percent-decoding.

## Consequences

`AzureStorageUploadQueryTests` pins it. Any other parameter (the SAS fields, `timeout`) is sent as before.