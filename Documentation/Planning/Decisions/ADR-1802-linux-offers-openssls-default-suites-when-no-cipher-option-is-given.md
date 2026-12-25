# ADR-1802: Linux offers OpenSSL's default cipher suites when no cipher option is given

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7150, STD-592)
- Amends: [ADR-0011](ADR-0011-cipher-options-follow-schannel-on-windows-and-are-honoured-elsewhere.md) ("When neither is given, no policy is set")

## Context

Without a `CipherSuitesPolicy`, .NET on Linux offers a short list of its own rather than OpenSSL's `DEFAULT`. A TLS 1.2 server limited
to a suite outside it refused Curl with exit 35 `handshake failure`. The list lacks every DHE-RSA suite, ECDHE-RSA-CHACHA20-POLY1305,
the CBC suites with SHA-1 and the RSA key exchange suites. curl offers OpenSSL's default list, and so did Curl with `-v`, which
uses the hand-built TLS client.

## Decision

- On Linux `SslStreamTlsProvider` (`OffersOpenSslDefaultSuites`) sets a policy when neither `--ciphers` nor `--tls13-ciphers` is given:
  `OpenSslCipherSuites.DefaultTls13Suites` then `DefaultTls12Suites`, the lists already used when only one option is given and by the
  hand-built client. OpenSSL's security level still drops what the machine's configuration refuses.
- Windows is unchanged: Schannel chooses its own suites, as curl's Schannel build does.
- macOS is unchanged: .NET uses Apple's TLS there, whose default list was not measured.

## Consequences

- The offer no longer follows a cipher list the machine sets in `openssl.cnf`, which curl would follow. ADR-0011 already accepted this
  when only one of the options is given.
- .NET keeps no OpenSSL context, and so resumes no session within a run, when a policy is set. Measured against `openssl s_server`, two
  connections in one run made two full handshakes before this change too, with TLS 1.2 and 1.3, so nothing measurable was lost. curl
  resumes the second.
