# ADR-1480: A registeredID name under name constraints is refused as each platform build refuses it

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation (BL-6107)

## Context

`CertificateNameConstraints` read neither registeredID subtrees nor registeredID alternative names, so
below a non-self-signed `--cacert` anchor a server certificate carrying an excluded registeredID was
accepted. Measured on Windows with `X509Chain` (CryptoAPI, the chain engine curl's Schannel build uses),
a root-anchored chain whose intermediate carries name constraints, and with `openssl verify` 3.5.9:

| CA constraints | Leaf names beside `DNS:localhost` | CryptoAPI | OpenSSL |
| --- | --- | --- | --- |
| a registeredID subtree | any registeredID | not supported | error 51 |
| a registeredID subtree | none | no error | OK |
| DNS subtrees only | a registeredID | not supported | OK |
| a registeredID and a broken DNS subtree | a registeredID | not supported and not permitted, or excluded | error 47 or 48 |

Curl 8.21.0 (Schannel) with `--cacert <intermediate> --ssl-no-revoke` against a loopback TLS server
prints `schannel: error 0x00001000` (exit 60) for the registeredID cases, `0x00009000` with an excluded
DNS name too, and succeeds for the leaf with no registeredID.

## Decision

- The Schannel build answers `CERT_TRUST_HAS_NOT_SUPPORTED_NAME_CONSTRAINT` (`0x1000`) for a server
  certificate with a registeredID name whenever a CA above it carries name constraints, OR-ed with the
  not-permitted or excluded bit its other names earn, since curl prints the whole trust error mask.
- The OpenSSL build answers `X509_V_ERR_UNSUPPORTED_CONSTRAINT_TYPE` (51) only when a registeredID
  subtree applies to the name, in the order OpenSSL takes the names.

## Consequences

`curl --cacert <constrained intermediate>` refuses these chains with exit 60 on both builds, as the
root-anchored chain already does through the platform's own engine.
