# ADR-1533 — s3, gs, az, abfs, abfss and oci refuse -d, --data-binary, -F and --json with exit 4, naming -T

- Status: Accepted
- Date: 2026-12-02
- Task: BL-6242
- Decided by Claude under Stewart's delegation.

## Context

The outside fitness review of 2026-12-02 (EXT-135) found that `curl -d data s3://bkt/obj` (and
`--data-binary`, `-F`, `--json` on `gs://`, `az://`, `abfs://`, `abfss://` and `oci://`) sent a plain `GET`
and exited 0, so the data a script asked to send was silently dropped. ADR-1249 and ADR-1238 already refuse
`-I` and an unsendable `-X` for these schemes; the request-body options were not covered.

These schemes are Curl's extensions (ADR-0999), judged against their own documentation, not against curl.
Uploading `-d` data would need a second upload path beside `-T` (a `-d` body is form-encoded text, and `-F`
is multipart, neither is an object's content), so refusing is the smallest change that never drops the data.

## Decision

`RequestBodyOptionRefusal.RefusalOf(ITransferContext)` in `Curl.Protocol.Abstractions` returns
`<scheme>:// does not support -d, --data-binary, -F or --json; it sends no request body, use -T to upload`
when `PostData` or `Http.Body` is set. Each scheme's `<Scheme>RequestMethod.RefusalOf` returns it after
its `-I` and `-X` checks, so the handler fails with exit 4 (`CURLE_NOT_BUILT_IN`) before any connection.
The check is shared in Abstractions because every extension may reference it and none may reference another.
`-G` (data moved to the query) leaves `PostData` unset and is unaffected.

## Consequences

- No storage or registry scheme reports success for a body it did not send.
- A script that passed `-d` to these schemes now fails fast with exit 4 and is told to use `-T`.
- `--ai-help` names none of these schemes, so it needs no change.
