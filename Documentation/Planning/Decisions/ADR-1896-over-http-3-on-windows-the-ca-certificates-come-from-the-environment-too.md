# ADR-1896: over HTTP/3 on Windows the CA certificates come from the environment too

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-0682, ADR-1867

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7276.

## Context

Curl reads `CURL_CA_BUNDLE`, `SSL_CERT_DIR` and `SSL_CERT_FILE` off Windows only, because Schannel reads none of them (ADR-0682). HTTP/3 on
Windows is matched to curl.se's LibreSSL build, which does.

Measured on 2026-12-24 on Windows with curl 8.24.0 (LibreSSL 4.4.1) against servers on the same computer under two private roots, A and C:

| Environment, `--http3-only` | Root A | Root C |
|---|---|---|
| none | 60 | 60 |
| `CURL_CA_BUNDLE`, `SSL_CERT_FILE` or `SSL_CERT_DIR` (hashed) names C | 60 | 0 |
| `CURL_CA_BUNDLE` names C, the other two A | 60 | 0 |
| `SSL_CERT_FILE` names A, `SSL_CERT_DIR` C | 0 | 0 |
| `CURL_CA_BUNDLE` is empty, `SSL_CERT_FILE` names C | 60 | 0 |
| `CURL_CA_BUNDLE` is missing or holds no certificate, or `SSL_CERT_FILE` is missing | 77 | 77 |
| `SSL_CERT_DIR` is missing | 60 | 60 |
| `CURL_CA_BUNDLE` names C, with `--cacert A` or `--capath <A>` | 0 | 60 |
| `CURL_CA_BUNDLE` is missing, with `-k` | 0 | 0 |

- `--ca-native` changes one row: a file that cannot be used is passed over, so 77 becomes 60, as with `--cacert` (ADR-1867).
- With `--http3` each variable gives the same as with `--http3-only` where the server has HTTP/3. Where it has TCP only, that build uses the
  variable over TCP as well (root C 0), since its TCP connections run on LibreSSL too.

Not measured: a server the Windows stores trust. A public one was refused with `CURL_CA_BUNDLE` and accepted with `--ca-native` beside it on
2026-12-23 (BL-7276). The self-signed .NET development certificate, which this computer's stores trust, curl refuses with exit 60 in every row
but `-k`; Curl accepts it where it trusts the stores.

## Decision

- On the Windows build `CaCertificateEnvironment` reads the three variables by the same rules as elsewhere, into
  `Http3CaCertificateFile` and `Http3CaCertificateDirectory`, and `EngineToolOptions` carries them to `TlsClientOptionsMapping.ForQuic`, which gives them to the QUIC connect as if they
  were `--cacert` and `--capath`.
- Over TCP Windows still reads none, the fallback of `--http3` included: that connection is Schannel's, which curl's Schannel build does not
  give them.
- Only the command line does this. `Curl.Api` and `Libcurl` read no environment variable for it, as libcurl does not.

## Consequences

- A `CURL_CA_BUNDLE` set for another tool now decides what HTTP/3 trusts on Windows: a public server is refused when the file does not hold its
  root, as in curl.
- `--libcurl` does not show the locations on Windows, because its program would use them over TCP too.
