# ADR-1994: A server's wrong signature in the handshake is worded as OpenSSL does

- **Status:** Accepted
- **Date:** 2026-12-27

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7431.

## Context

A CertificateVerify (TLS 1.3) or ServerKeyExchange (TLS 1.2 and below) whose signature is wrong ended with
`error:0A00041B:SSL routines::tlsv1 alert decrypt error`. Measured on 2026-12-27 on Linux with curl 8.24.0 on OpenSSL 3.5.10, against a server on
the same computer: 211 wrong signatures over TLS 1.3, 1.2 and 1.0. Each ended with exit 35, a `decrypt error` alert and
`TLS connect error: <error>`, where `<error>` is the first that OpenSSL queued:

| Key, and what is wrong | `<error>` |
|---|---|
| RSA, what the signature decrypts to | that of ADR-1817 for a wrongly signed certificate |
| RSA PKCS #1, of another length than the key | `error:02000077:rsa routines::wrong signature length` |
| RSA PSS, longer than the key | `error:0200006C:rsa routines::data greater than mod len` |
| RSA PSS, shorter than the key | that of the block it decrypts to |
| ECDSA, DSA: no DER of two integers, or one of them negative | `error:0A00007B:SSL routines::bad signature` |
| ECDSA: an integer that is 0 or not below the order of the curve | `error:0800009C:elliptic curve routines::bad signature` |
| ECDSA, DSA: empty or any other; Ed25519, Ed448, ML-DSA: any | `error:030000EA:digital envelope routines::provider signature failure` |

A certificate signed with RSA PSS under a key of another size gave the same two answers, where Curl said `wrong signature length`.

## Decision

- `TlsHandshakeFailure.RefusedSignature` carries the signature, the server's key and the hash of an RSA PSS signature.
- `OpenSslSignatureFailure` words it, with the code that words a wrongly signed certificate. That code now answers a PSS signature of
  another length as measured, for certificates too.
- The Schannel build is unchanged.

## Consequences

- No signature Curl refused is accepted: only the text changes.
- The order is known for P-256, P-384 and P-521. For a brainpool curve only 0 is outside the group; a larger integer is worded as any
  other wrong signature. Brainpool keys were not measured.
- An RSA key that the platform cannot import is worded as a failure of the provider.
- An ML-DSA signature is pinned by a unit test only. Curl ran on OpenSSL 3.0.13, which cannot read an ML-DSA certificate, so it refused that
  server, valid signature included, with `error:0580006C:x509 certificate routines::unable to get certs public key`.
