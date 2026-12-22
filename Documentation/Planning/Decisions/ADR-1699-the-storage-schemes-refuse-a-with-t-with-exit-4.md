# ADR-1699: The storage schemes refuse `-a` with `-T` with exit 4

- Status: Accepted
- Date: 2026-12-22
- Task: BL-6984
- Decided by Claude under Stewart's delegation.
- Extends the refusals of ADR-1557.

## Context

`s3`, `gs`, `az`, `abfs`, `abfss` and `oci` took `-a -T` as a plain upload, so the object was replaced by the new
bytes and curl exited 0 (fitness finding EXT-231). ADR-1557 says an option a scheme cannot honour is refused, never
silently ignored. None of these transfers adds to the end of an existing object: an append would need a different
object type (Azure append blobs), a read and rewrite that races other writers, or has no form at all (OCI).

## Decision

`UnsentRequestOptionRefusal` refuses `-a`/`--append` on an upload, so the transfer ends with exit 4 (`NotBuiltIn`)
before any connection and the object is untouched. `-a` without `-T` is let through, as there is nothing to append.
`Libcurl` `CURLOPT_APPEND` and the API hosts are refused the same way.

## Consequences

`UnsentRequestOptionRefusalTests` and each scheme's refusal tests pin it. Not measured against a storage server.