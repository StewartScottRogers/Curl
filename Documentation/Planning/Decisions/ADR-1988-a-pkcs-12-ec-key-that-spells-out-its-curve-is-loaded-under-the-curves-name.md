# ADR-1988: A PKCS#12 EC key that spells out its curve's parameters is loaded under the curve's name

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7377.

## Context

`openssl ecparam -param_enc explicit` writes a key that gives the curve's prime, coefficients, base point and order instead of its
name. Measured on 2026-12-26 with curl 8.24.0 on Linux (OpenSSL) against `openssl s_server -verify`: it sends such a PKCS#12
certificate on prime256v1, secp384r1 and secp521r1, and none on secp256k1. Curl sent none on any: .NET's `SslStream` on Linux
does not sign with an explicit-parameter key, and does with the same key under the curve's name.

The `curl.exe` of Windows (8.23.0, Schannel) fails all four with exit 35 (`SEC_E_UNKNOWN_CREDENTIALS`). The LibreSSL build loads
the first three.

## Decision

On the OpenSSL and LibreSSL paths Curl rewrites the key's `PrivateKeyInfo` to name the curve, recognised by its order, for those
three curves only. secp256k1 is left as it is, so no certificate is sent, as curl does. The Schannel path does not change.

## Consequences

Only the order is compared: a key that spells out one of these orders with other parameters would be loaded on the named curve, and
its certificate would then not match it. Explicit-parameter keys in separate PEM or DER files, and the Brainpool curves, were not
measured.
