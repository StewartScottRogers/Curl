# ADR-1914: the Windows build refuses a client certificate LibreSSL has no type for over HTTP/3

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1892

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7308.

## Context

curl's Windows build dials HTTP/3 with LibreSSL, which signs with RSA, RSASSA-PSS and EC keys alone. Curl loaded an Ed25519, Ed448, ML-DSA
or DSA client certificate there too. Measured on 2026-12-24 with the official curl 8.24.0 for Windows and `--http3-only -v`: each is
exit 58, whatever `--key` and `--key-type` say.

| The client's certificate | PEM and DER | PKCS#12 |
|---|---|---|
| Ed25519, DSA | `could not load ... client certificate`, `unknown certificate type` | `could not load PKCS12 client certificate`, `unknown certificate type` |
| Ed448, ML-DSA | `could not load ... client certificate`, `unsupported algorithm` | `could not parse PKCS12 file`, `unsupported algorithm` |

A certificate after the client's own in a PEM file may be Ed25519 or DSA, but Ed448 and ML-DSA are refused there too. One beside the
client's in a PKCS#12 file is not judged.

## Decision

`ClientCertificateLoader` refuses them as measured when it loads for `ClientCertificateLibrary.LibreSsl`: before it reads the key of a PEM or DER file, and by the certificate or key of a PKCS#12 one.
`LibreSslClientCertificateKeyType` holds the two lists. An algorithm on neither is taken for one LibreSSL does not know.

## Consequences

- The OpenSSL build and the Schannel build over TCP load what they loaded before.
- A script that sends such a certificate over HTTP/3 on Windows now ends with exit 58, as it does with curl.
