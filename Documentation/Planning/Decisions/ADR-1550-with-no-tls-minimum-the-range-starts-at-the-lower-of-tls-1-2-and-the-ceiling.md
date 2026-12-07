# ADR-1550: With no TLS minimum the range starts at the lower of TLS 1.2 and the ceiling

- Status: Accepted
- Date: 2026-12-07
- Task: BL-6484
- Decided by Claude under Stewart's delegation.
- Amends ADR-0138 and ADR-0886, which started the range at TLS 1.0 under a ceiling below TLS 1.3.

## Context

ADR-0138 (BL-502) and ADR-0886 (BL-3533) started the offered range at TLS 1.0 whenever
`--tls-max` set a ceiling below TLS 1.3 and no `--tlsv1.x` option set a minimum. The fitness
review of 2026-12-07 (STD-330) found that this let `--tls-max 1.2` complete a handshake with a
TLS 1.0 or TLS 1.1-only server, which curl refuses.

Measured 2026-12-07 against `openssl s_server -www -tls1` and `-tls1_1` with
`-cipher DEFAULT@SECLEVEL=0`:

- Windows' curl 8.23.0 (Schannel): `--tls-max 1.2` against either server, and `--tls-max 1.1`
  against the TLS 1.0 one, exit 35 with `SEC_E_ALGORITHM_MISMATCH (0x80090331)`.
  `--tls-max 1.1` against the TLS 1.1 server, `--tls-max 1.0` against the TLS 1.0 one and
  `--tlsv1.0 --tls-max 1.2` against either connect.
- Ubuntu's curl 8.18.0 (OpenSSL 3.5.5) with `--ciphers DEFAULT@SECLEVEL=0`: the same floor;
  `--tls-max 1.2` against either server, and `--tls-max 1.1` against the TLS 1.0 one, exit 35
  with `error:0A000102:SSL routines::unsupported protocol`.

## Decision

With no minimum, the range starts at `TlsVersionRange.DefaultMinimumUnder(ceiling)`: TLS 1.2,
or the ceiling itself when it is below TLS 1.2. `TlsVersionRange.ToSslProtocols` (the
`SslStream` route) and `HandBuiltTlsProvider`'s TLS 1.2 hello settings (the hand-built route)
both apply it, for both builds. An explicit `--tlsv1.0` or `--tlsv1.1` minimum is unchanged.

## Consequences

Curl and curl 8.23.0 give the same exit code and line for every case above (measured on
Windows). `FitnessStd330Tests` pins the range and the hand-built route's answers for both
builds.
