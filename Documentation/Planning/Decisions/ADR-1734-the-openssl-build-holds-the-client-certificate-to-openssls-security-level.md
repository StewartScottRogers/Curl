# ADR-1734: The OpenSSL build holds the client certificate to OpenSSL's security level

- Status: Accepted
- Date: 2026-12-22
- Decision: Decided by Claude under Stewart's delegation (BL-7074)
- Relates to: [ADR-1676](ADR-1676-the-openssl-build-sends-every-certificate-of-the-cert-file.md), [ADR-1684](ADR-1684-the-openssl-build-holds-the-servers-chain-to-openssls-security-level.md)

## Context

ADR-1684 gave server chains OpenSSL's security level and left `--cert` alone. Measured on 2026-12-22 with curl 8.24.0 on
OpenSSL 4.1.1 (Linux) against `openssl s_server`, at the default level 2 (`ee` and `ca` stand for
`error:0A00018F:SSL routines::ee key too small` and `error:0A00018D:SSL routines::ca key too small`):

| `--cert` | Answer |
|---|---|
| RSA 1024, DSA 1024 or P-192 key, PEM or DER | exit 58 before any handshake: `could not load PEM client certificate from <file>, OpenSSL error <ee>, (no key found, ...)`, `ASN1` in place of `PEM` for DER |
| The same as PKCS#12 | exit 58, `could not load PKCS12 client certificate, OpenSSL error <ee>` |
| A PEM file with a weak further certificate | exit 58 with `<ca>` in the PEM text |
| A PKCS#12 file with one | exit 0 when the server asks for no certificate; else an `internal_error` alert and exit 35, `TLS connect error: <ca>`, over TLS 1.2 and 1.3 |
| SHA-1 or MD5 signature, on the certificate or an intermediate | accepted |

A weak key is reported before a missing or wrong `--key` and a bad `--key-type`, after a bad `--cert-type`.
`@SECLEVEL=` in `--ciphers` (`--proxy-ciphers` for an HTTPS proxy) moves the level: 0 and 1 accept 1024 bits, 3 refuses 2048.

curl 8.18.0 on OpenSSL 3.5.5 refuses a SHA-1 signed certificate that is not self-signed: exit 58, `ca md too weak`. The two
runs differ in both versions, so which one changed this was not determined.

HTTP/3 stays at level 2 whatever `--ciphers` says, and reports `Failed to connect to <host>:<port> after <n> ms: Problem with the
local SSL certificate`, with the reason as a `-v` line. Every other `--cert` failure over HTTP/3 has that shape too. curl.se's Windows
build, whose HTTP/3 runs on LibreSSL, loads the 1024-bit certificate.

## Decision

- `ClientCertificateLoader` rates each key with `CertificateSecurityLevel.OfKey` against `OpenSslSecurityLevel.Of(options)`: level 2 for
  HTTP/3 off Windows, and no level on Windows, for the Schannel build and for HTTP/3 alike.
- Signatures are not rated: Curl matches 8.24.0 as measured.
- A PKCS#12 file's weak further certificate is carried as `TlsClientCertificate.IsChainRefused`, which ends the handshake with
  `internal_error` once the server asks for the certificate.
- `QuicDialer` reports every `--cert` failure with curl's "Failed to connect to" line.

## Consequences

- A 1024-bit client certificate that worked with Curl on Linux and macOS now needs `--ciphers DEFAULT@SECLEVEL=1`, as with curl.
- On Windows the HTTP/3 `-v` line still words the reason with OpenSSL's error string, where curl.se's build gives LibreSSL's.
- What curl prints when a server asks over HTTP/3 for a PKCS#12 certificate with a weak issuer was not measured.
