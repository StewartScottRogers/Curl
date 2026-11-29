# ADR-1494: x400Address and ediPartyName names under name constraints are refused as registeredID ones are

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation (BL-6128)

## Context

`CertificateNameConstraints` read neither x400Address (`[3]`) nor ediPartyName (`[5]`) subtrees or
alternative names, so below a non-self-signed `--cacert` anchor a server certificate carrying an excluded
one was accepted: the gap ADR-1487 closed for registeredID. Measured on Windows with `X509Chain`
(CryptoAPI, the chain engine curl's Schannel build uses), a root-anchored chain whose intermediate carries
name constraints, and with `openssl verify` 3.5.9. Both kinds answered alike:

| CA constraints | Leaf names beside `DNS:localhost` | CryptoAPI | OpenSSL |
| --- | --- | --- | --- |
| a subtree of the name's kind, permitted or excluded, matching or not | the name | `0x1000` | error 51 |
| a subtree of that kind | none | `0` | OK |
| DNS subtrees, or the other of the two kinds | the name | `0x1000` | OK |
| the kind excluded or permitted, and a broken DNS subtree | the name | `0x9000` or `0x5000` | error 48 or 47 |

## Decision

Treat x400Address and ediPartyName as ADR-1487 treats registeredID: neither build compares one with a
subtree.

- The Schannel build answers `CERT_TRUST_HAS_NOT_SUPPORTED_NAME_CONSTRAINT` (`0x1000`) for a server
  certificate with such a name whenever a CA above it carries name constraints, OR-ed with the
  not-permitted or excluded bit its other names earn.
- The OpenSSL build answers `X509_V_ERR_UNSUPPORTED_CONSTRAINT_TYPE` (51) only when a subtree of the
  name's kind applies to it, in the order OpenSSL takes the names.

## Consequences

`curl --cacert <constrained intermediate>` refuses these chains with exit 60 on both builds, as the
platform's own engine does below a root anchor.
