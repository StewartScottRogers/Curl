# ADR-2054: A handler that runs its own TLS 1.2 handshake asks the provider what the TLS options allow

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7714 and BL-7715, fitness findings EXT-348 and EXT-349)

## Context

`coaps://` runs a hand-built DTLS 1.2 handshake. It saw the TLS options only through `ITlsProvider`, which answered one
question, whether a server's chain is trusted. So `--tls-max 1.1`, `--tlsv1.3`, `--ciphers NOPE` and `--cert nosuch.pem` were
all ignored, and the transfer ended with exit 0 over a connection the options forbid. curl has no `coaps`; for `https` it
ends these with exit 35, 35 or 59, and 58.

## Decision

`ITlsProvider.TermsOfOwnTls12Handshake` takes the cipher suites a handler can run and gives `OwnHandshakeTerms` (named `Tls12HandshakeTerms` until ADR-2057): the
suites it may offer and the client certificate to present, or a refusal with its exit code. `coaps` asks before it sends
its first datagram.

- **Version.** A range without TLS 1.2, from the options or from Windows' settings (ADR-2042), is exit 35. DTLS 1.2 is the
  only version `coaps` speaks, and it counts as TLS 1.2.
- **Ciphers.** `--ciphers` is read as the matched build reads it: ALG_IDs on Windows, OpenSSL names elsewhere. A list the
  build refuses is exit 59, one that leaves no suite `coaps` runs is exit 35. Without a list all three suites are offered,
  TLS_ECDHE_ECDSA_WITH_AES_128_CCM_8 included, which RFC 7252 section 9.1.3.3 makes mandatory and neither build offers by
  itself. `@SECLEVEL=` above OpenSSL's default of 2 takes out the suites below it. At level 2 a CCM_8 suite stays when the
  list names it, where OpenSSL would drop it.
- **Client certificate.** `--cert` and `--key` load as for `https`, with the same exit 58. The certificate is sent, with a
  CertificateVerify, when the server asks for one; its chain goes in fragments of at most 1200 bytes. If its key fits none
  of the server's signature schemes the transfer ends with exit 58. TLS would send an empty Certificate and go on, which
  leaves the option out without a word. With no `--cert` the answer to a request is an empty Certificate (RFC 5246 section
  7.4.6); before, a server that asked for one could not be reached at all.
- **A provider that cannot tell** refuses with exit 35, as the default of `VerifyServerCertificateChain` refuses a chain.

## Consequences

`--curves`, `--sigalgs` and a cipher suite an administrator turned off in Windows are part of the terms since [ADR-2065](ADR-2065-coaps-offers-only-what-curves-sigalgs-and-windows-settings-leave.md).
