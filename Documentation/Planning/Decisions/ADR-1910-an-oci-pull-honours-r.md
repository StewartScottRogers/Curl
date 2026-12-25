# ADR-1910: An `oci://` pull honours `-R`

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7313
- Decided by Claude under Stewart's delegation.
- Extends ADR-1900, which left `oci` alone.

## Context

`-R` on an `oci://` pull was ignored with exit 0. ADR-1557 has a scheme refuse an option it cannot honour. A registry, or
the object storage it redirects a blob to, may send `Last-Modified`; the OCI Distribution Specification does not require it.

## Decision

`-R` is honoured, as for the storage schemes: a successful transfer carries the `Last-Modified` of the last response, the
one that carried the content after any token request and redirect, read as curl reads a date. No header, or the instant
one second before the epoch, leaves the time alone, as curl does over http. It is not refused, since a server without the
header is the same case over http, which curl accepts.

## Consequences

`FitnessRemoteTimeTests` pins it.
