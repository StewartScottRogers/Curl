# ADR-1591 — abfs:// is plain HTTP and abfss:// is TLS, as in Hadoop's ABFS driver

- **Status:** Accepted
- **Date:** 2026-12-09
- **Task:** BL-6606
- **Supersedes:** the "`abfs` is TLS as well as `abfss`" sentence of ADR-1105

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6606.

## Context

ADR-1105 sent every Azure Storage request over HTTPS to port 443, `abfs://` included, on the reasoning that the services refuse
plain HTTP. Surly's bug report of 2026-12-09 (finding 3) showed the cost: `curl --oauth2-bearer t abfs://data@127.0.0.1:47811/x`
started TLS against a plain listener and failed with exit 35, and `--proto-default http` did not help. In Hadoop's ABFS driver
the two schemes differ in that one thing: `abfs` is plain HTTP and `abfss` is TLS. The extension is tested against its
specification (ADR-0999), and that specification is Hadoop's scheme definitions.

## Decision

- `abfs://` connects without TLS; its default port is 80, and the `Host` header names the port unless it is 80.
- `abfss://` and `az://` connect with TLS; their default port is 443, and `Host` names the port unless it is 443.
- A port in the URL is used for either scheme. `AzureStorageEndpoint.UseTls` carries the choice to the connector.
- `curl --extensions` (azure-storage) and `--ai-help extensions` say which scheme is plain and which is TLS.
- The proxy variables are unchanged (ADR-1297): `abfs_proxy`, else `https_proxy`.

## Consequences

An `abfs://` URL aimed at the real service (which refuses plain HTTP) now fails with the service's own answer; `abfss://` is the
URL for it. A bearer token or SAS sent on `abfs://` crosses the network unencrypted, as it does in Hadoop; the help says so.
