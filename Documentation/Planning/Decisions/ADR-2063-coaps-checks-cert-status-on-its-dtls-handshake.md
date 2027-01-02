# ADR-2063: coaps checks --cert-status on its own DTLS handshake (BL-7734)

Decided by Claude under Stewart's delegation.

## Status

Accepted

## Context

`coaps://` neither asked its server for a stapled OCSP response nor judged one, so `--cert-status` was silently not checked. ADR-2061 covered a handler's own QUIC handshake only.

## Decision

- `TermsOfOwnTls12Handshake` gives the same judge as the QUIC terms when `--cert-status` is given, on Windows too.
- The DTLS ClientHello then carries `status_request`, and the server's CertificateStatus is read after its Certificate (RFC 6066 section 8).
- A refused or missing response is exit 91 before the key exchange is sent, so no request leaves.
- `TlsClientOptions.RequiresCertificateStatusOfOwnQuicHandshake` is renamed `RequiresCertificateStatusOfOwnHandshake`.

## Consequences

Every handshake a handler runs itself now checks `--cert-status`.
