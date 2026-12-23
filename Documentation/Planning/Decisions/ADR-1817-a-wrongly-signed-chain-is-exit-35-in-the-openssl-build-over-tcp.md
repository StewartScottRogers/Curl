# ADR-1817 — A wrongly signed chain is exit 35 in the OpenSSL build over TCP

- **Status:** Accepted
- **Date:** 2026-12-23

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7223.

## Context

A server chain whose issuer has a trusted root's name but another key ended with exit 60,
`SSL certificate problem: certificate signature failure`. Measured on 2026-12-23 on Linux with curl 8.24.0 on
OpenSSL 4.1.1 against `openssl s_server` 3.5.5, over TLS 1.2 and 1.3: curl exits 35 with
`curl: (35) TLS connect error: <error>`, `%{ssl_verify_result}` 1, and `-v` shows a `decrypt error` alert. `-k`
accepts the chain with verify result 20.

| Issuer's key, and what is wrong | `<error>` |
|---|---|
| ECDSA (P-256, P-384) or Ed25519, another key, or a changed certificate | `error:030000EA:digital envelope routines::provider signature failure` |
| RSA, another key or a flipped signature bit | `error:0200008A:rsa routines::invalid padding` |
| RSA of another size | `error:02000077:rsa routines::wrong signature length` |
| RSA, signature not below the modulus | `error:02000084:rsa routines::data too large for modulus` |
| RSA, right key, changed certificate (PKCS #1 or PSS) | `error:02000068:rsa routines::bad signature` |
| RSA-PSS, another key | `error:02000086:rsa routines::last octet invalid` or `error:02000085:rsa routines::first octet invalid` |

An intermediate signed by the other key answers the same. Where key identifiers or the signature's algorithm
already tell the roots apart, curl exits 60 with `unable to get local issuer certificate`.

## Decision

Match it, over TCP: exit codes are what scripts read, and it is the message of the OpenSSL release curl's build
links, not a fault in curl's own code, so it is not recorded as a curl defect (ADR-1611). `OpenSslSignatureFailure`
derives the error from the issuer's key and the signature. The Schannel build is unchanged.

HTTP/3 keeps exit 60: curl was not measured there.

## Consequences

No chain curl refuses is accepted: only the code and message of a refusal change. An issuer with an RSA-PSS key
was not measured.
