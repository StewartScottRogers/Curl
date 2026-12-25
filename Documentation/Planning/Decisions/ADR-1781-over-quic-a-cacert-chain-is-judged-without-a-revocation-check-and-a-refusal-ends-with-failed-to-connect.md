# ADR-1781: Over QUIC a --cacert chain is judged without a revocation check, and a refusal ends with "Failed to connect to"

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7129)
- Relates to: [ADR-0321](ADR-0321-the-schannel-build-checks-revocation-for-a-cacert-chain.md) (TCP only from now on), [ADR-0144](ADR-0144-http-3-is-hand-built-over-a-hand-built-quic-and-http3-races-tcp-as-curls-ngtcp2-build-does.md) (whose "the verifier's message" for exit 60 this replaces)
- Amended by [ADR-1852](ADR-1852-http3-starts-tcp-half-the-head-start-after-the-clienthello-when-the-server-is-silent.md) (2026-12-23, BL-7280): under `--http3` the message is the QUIC attempt's when it failed first while both ran.

## Context

On Windows `QuicDialer` judged a certificate as the Schannel build does over TCP, but curl.se's Windows build runs QUIC on LibreSSL.
Measured on 2026-12-23 with curl 8.24.0 on Windows (LibreSSL) and Linux (OpenSSL 4.1.1) against a .NET `QuicListener`.

**Revocation, `--http3-only --cacert root.crt`, the same on both:**

| Server certificate | curl |
|---|---|
| From a private root, no revocation endpoint | exit 0 |
| Revoked by the list its CRL distribution point serves | exit 0; the list was never fetched |
| The same, with `--crlfile` naming that list | exit 60 |

The same revoked certificate over TCP is refused by the Windows build, so the server's list was good.

**The refusal.** The error is always `curl: (N) Failed to connect to <host>:<port> after N ms: <words>`. Under `-v`:

| Case | Lines before the two `failed` lines |
|---|---|
| Unknown issuer, expired, not yet valid, self-signed | none |
| Wrong host name | the handshake and certificate, then `SSL: no alternative certificate subject name matches target hostname '<host>'` |
| `--pinnedpubkey` mismatch (exit 90) | the handshake and certificate, then `SSL: public key does not match pinned public key` |

`%{ssl_verify_result}` is 1 for a refused certificate, 0 for a pin mismatch on a verified chain, and 20 under `-k` for an unknown issuer.

**`--http3` when the QUIC and the TCP attempt both fail:** the exit code is the QUIC attempt's and the message the TCP attempt's. Measured
on Linux with a certificate each attempt refuses (60, 90), a refused certificate over QUIC and no TCP listener (60 with `Could not connect
to server`), and no QUIC server and a refused certificate over TCP (7 with the certificate's reason); on Windows with neither listening
(56 with `Could not connect to server`) and a refused certificate on both.

## Decision

- With `--cacert` or `-k`, `QuicDialer` judges the certificate as the OpenSSL build does on every platform. That checks no revocation
  except `--crlfile`'s.
- Without either, the Windows stores judge it as before, a revoked certificate included. What curl does there was not measured, and a check
  is not dropped without a measurement.
- A refusal is worded as in the table.
- When both attempts of `--http3` fail, the transfer ends with the QUIC attempt's exit code and the TCP attempt's message. ADR-0144
  measured the QUIC attempt's message with curl 8.18.0.

## Consequences

- On Windows `--cacert` over HTTP/3 accepts a certificate its issuer has revoked, as curl does. `--crlfile` is the way to refuse one.
- Curl refuses the certificate before its `CertificateVerify` is read, so on a wrong name or pin the `SSL connection using` line on Linux ends in
  `UNDEF` where curl names the signature type.
- Under `--http3` the reason an extension's certificate check refused the QUIC chain (`--dane` and the like) is not shown when the TCP attempt
  fails for another reason; the exit code stays 60 and nothing is sent. `--http3-only` shows it.
- macOS was not measured.