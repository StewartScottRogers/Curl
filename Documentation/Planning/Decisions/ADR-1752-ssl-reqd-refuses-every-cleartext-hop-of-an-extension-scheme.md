# ADR-1752: `--ssl-reqd` refuses every cleartext hop of an extension scheme

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation

## Context

ADR-1704 refuses the extension schemes that are always cleartext. It left out the ones that are TLS unless
something points them elsewhere (`s3`, `gs`, `az`, `abfs`, `oci`), `dns://`, and the schemes a `curl-proto`
helper serves (BL-7105).

## Decision

- `s3`, `gs`, Azure Storage and `oci` open their connections through `SslRequiredConnector`
  (`Curl.Extension.Abstractions`). Under `--ssl-reqd` it fails a connection without TLS with exit 64 before it
  is opened: `Requested SSL level failed: minio:9000 is not TLS, which --ssl-reqd requires`. One place covers
  an `http://` endpoint variable, `abfs://`, and an `oci` token realm, redirect or upload location in `http://`,
  whether or not that hop would have carried a credential.
- `dns://` over `udp` (the default) or `tcp` is refused with exit 64 and names the TLS transports. It does not
  switch transport by itself: that would change the server port and what is queried without being asked.
- A `curl-proto` helper is refused: the helper protocol cannot tell it to use TLS.
- `--ssl` (try) changes nothing.

## Rejected

A check in each handler on its configured endpoint: a later redirect or token realm would slip past it.
