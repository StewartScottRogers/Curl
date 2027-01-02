# ADR-2060: The `--cache-dir` key holds every certificate check the request asks for

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7730, fitness finding EXT-357). It extends ADR-1567.

## Context

ADR-1567 keys a cache entry on how far the transfer trusted the server. Three checks other extensions add, `--require-sct`,
`--mldsa-verify` and `--dane`, were not part of the key, so a request that asked for one was answered from a response fetched without
it: exit 0, and no connection for the check to judge. Curl's own `--cert-status`, `--crlfile`, `--proxy-crlfile` and
`--ssl-revoke-best-effort` were missing in the same way.

## Decision

- `CertificateCheckIdentity` adds the three extension checks, each with its value, to the key material.
- `ExtensionTlsTrust` carries the four curl options, and `TlsTrustIdentity` adds them.
- A request with none of them keeps the key it had, so existing entries stay usable.
- As in ADR-1567 a file is keyed on its name, not its contents.

A composition test fails when a certificate check in `ExtensionCertificateCheckHookCatalogue` is not part of the key, so a check
added later cannot be forgotten.

## Rejected

**Serving an entry to any request whose checks are a subset of those it passed.** It saves a request now and then, and needs an
order between checks and their values that is easy to get wrong.
