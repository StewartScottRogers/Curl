# ADR-2061: A handler's own QUIC handshake checks `--cert-status`, as `--http3` does

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7727, fitness finding EXT-354). It extends ADR-2057.

## Context

`webtransport://`, and `dns://` with `--dns-transport quic`, neither asked the server for a stapled OCSP response nor judged one, so
`--cert-status` was silently not checked. `--http3` checks it in both curl builds (ADR-1795).

## Decision

- `OwnHandshakeTerms` holds a `StapledStatusRefusal` when `--cert-status` is given. `QuicHandshakeUnderTerms` then asks for the
  response and, once the handshake is over, fails with exit 91 unless it vouches for the certificate. Nothing of the transfer has
  been sent by then.
- The judge is the code `--http3` uses: the issuer is looked for in the verified chain, and under `-k` no response is good enough.
- On Windows too the option is checked, as over `--http3`, although Schannel ignores it over TCP.
  `TlsClientOptions.RequiresCertificateStatusOfOwnQuicHandshake` carries it there, because `RequireCertificateStatus` is off in that build.
- The message names the reason, such as `No OCSP response received`, and not `--http3`'s general `Failed to connect to` line.

## Consequences

`coaps://` runs a DTLS handshake of its own, which these terms do not cover.
