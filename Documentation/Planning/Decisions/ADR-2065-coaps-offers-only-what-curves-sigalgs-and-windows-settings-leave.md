# ADR-2065: `coaps` offers only what `--curves`, `--sigalgs` and Windows' settings leave

- Status: Accepted
- Date: 2027-01-02
- Decision: Decided by Claude under Stewart's delegation (BL-7723)
- Amends: [ADR-2054](ADR-2054-a-handler-that-runs-its-own-tls-1-2-handshake-asks-the-provider-what-the-tls-options-allow.md)

## Context

ADR-2054 left `--curves`, `--sigalgs` and a cipher suite an administrator turned off in Windows out of the terms. The `coaps`
handshake runs one group, secp256r1, and verifies three signature schemes. curl has no `coaps`; the rules are those each
curl build applies to its own `https` handshakes.

## Decision

- The terms carry the groups and signature schemes the options leave (`OwnHandshakeTerms.Groups` and `SignatureSchemes`).
- **OpenSSL build.** `--curves`, `--sigalgs` and `openssl.cnf` are read as for `https` under a TLS 1.2 ceiling: a refused
  list is exit 59. `coaps` offers the schemes it verifies that are left, and the suites one of them can sign for. Without
  secp256r1, or without such a suite, it ends with exit 35 before anything is sent.
- **Schannel build.** `--curves` and `--sigalgs` are ignored, as curl's Schannel build ignores them. A cipher suite Windows'
  settings turn off is not offered, and groups and signature algorithms Windows leaves out are treated as above.
- **TLS_ECDHE_ECDSA_WITH_AES_128_CCM_8** has no Windows name, so Windows' settings cannot name it. It is offered when
  Windows allows TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256, which shares its key exchange, authentication and cipher key.
  Treating it as off whenever Windows' list omits it would remove the suite RFC 7252 makes mandatory from every computer,
  as every Windows has a suite list.

## Consequences

`--sigalgs` does not narrow the scheme of the client's CertificateVerify, which is chosen from the server's list.
