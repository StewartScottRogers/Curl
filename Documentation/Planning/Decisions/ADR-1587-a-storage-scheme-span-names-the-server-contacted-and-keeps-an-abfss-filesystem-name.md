# ADR-1587 — A storage scheme's OTel span names the server contacted and keeps an abfss filesystem name

- **Status:** Accepted
- **Date:** 2026-12-09

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6591 (EXT-186).

## Context

ADR-1134 gives each HTTP span `server.address` and `server.port` from the transfer's URL. For `s3://bkt/k1` the URL's host is
the bucket and its port is -1; for `abfss://myfilesystem@acct/k1` the host is the account. Neither names the server the
handler contacted, and `url.full` redacted abfss's user-info position, which holds the filesystem name, as a credential.

## Decision

- `TransferReport` gains `ServerHost` and `ServerPort`: the server a handler contacted when that is not the URL's host. The S3
  and Azure Storage handlers set them from the endpoint they resolved (`AWS_ENDPOINT_URL`, or the account's service host).
- The span takes `server.address`/`server.port` from them when set, and from the URL otherwise.
- `url.full` keeps the user-info of an `abfs`/`abfss` URL, which has no password; one with `:` in it is redacted as before.

## Consequences

A transfer that fails before any response has no report, so its span still names the URL's host. The other storage handlers
(`gs`, OCI) are not changed here.
