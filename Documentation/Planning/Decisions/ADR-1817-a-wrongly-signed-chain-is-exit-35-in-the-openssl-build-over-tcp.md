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
| RSA of another size, PKCS #1 | `error:02000077:rsa routines::wrong signature length` |
| RSA of another size, PSS (BL-7431, ADR-1994) | `error:0200006C:rsa routines::data greater than mod len` for a smaller key; for a larger one, the first check the decrypted block fails |
| RSA, signature not below the modulus | `error:02000084:rsa routines::data too large for modulus` |
| RSA, right key, changed certificate (PKCS #1 or PSS) | `error:02000068:rsa routines::bad signature` |
| RSA, another key or a flipped signature bit | the first check the decrypted block fails, below |

What an RSA signature decrypts to under another key is chance. The likely errors are the first of each scheme below and the
last-octet one, but about one key in 256 gets past a check and gives another. BL-7244 measured each with certificates whose signatures
were made to decrypt to a chosen block, on the same curl and on one with OpenSSL 3.5.10, which answers alike.

| Decrypted block, in the order OpenSSL checks | `<error>` |
|---|---|
| PKCS #1, first octet not `00` | `error:0200008A:rsa routines::invalid padding` |
| PKCS #1, second octet not `01` | `error:0200006A:rsa routines::block type is not 01` |
| PKCS #1, an octet other than `FF` or `00` in the fill | `error:02000066:rsa routines::bad fixed header decrypt` |
| PKCS #1, a fill that never ends | `error:02000071:rsa routines::null before block missing` |
| PKCS #1, fewer than eight octets of fill | `error:02000067:rsa routines::bad pad byte count` |
| PSS, a bit set above the encoding | `error:02000085:rsa routines::first octet invalid` |
| PSS, last octet not `BC` | `error:02000086:rsa routines::last octet invalid` |
| PSS, no `01` before the salt | `error:02000087:rsa routines::salt length recovery failed` |
| PSS, a salt of another length than declared | `error:02000088:rsa routines::salt length check failed` |
| Either, all of that right but another digest | `error:02000068:rsa routines::bad signature` |

An intermediate signed by the other key answers the same. Where key identifiers or the signature's algorithm
already tell the roots apart, curl exits 60 with `unable to get local issuer certificate`.

## Decision

Match it, over TCP: exit codes are what scripts read, and it is the message of the OpenSSL release curl's build
links, not a fault in curl's own code, so it is not recorded as a curl defect (ADR-1611). `OpenSslSignatureFailure`
derives the error from the issuer's key and the signature. The Schannel build is unchanged.

HTTP/3 keeps exit 60: curl was not measured there.

## Consequences

No chain curl refuses is accepted: only the code and message of a refusal change. An issuer with an RSA-PSS key
was not measured, nor were PSS parameters Curl does not read, for which it says `bad signature`.
