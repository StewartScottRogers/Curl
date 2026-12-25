# ADR-1676: The OpenSSL build sends every certificate of the --cert file

- Status: Accepted
- Date: 2026-12-21
- Task: BL-6974 (fitness finding STD-518); widens ADR-1661's routing row to `-k`
- Decided by Claude under Stewart's delegation.

## Context

`ClientCertificateLoader` kept only the first certificate of a `--cert` file, so a server that knows only the root
could not build the client's chain and refused it with `unknown_ca`.

Measured on 2026-12-21 with curl 8.24.0 in `curlimages/curl:8.24.0` (OpenSSL 3.5.10, TLS 1.3) and
`i81b4u/byo-curl:8.24.0-2026121601` (OpenSSL 4.1.1, TLS 1.3 and TLS 1.2) against
`openssl s_server -Verify 5 -verify_return_error -CAfile root.pem -trace`, both alike:

| `--cert` file | Certificates sent |
|---|---|
| PEM: client, int (RSA, EC and Ed25519; the key in its own file, encrypted, or between the two certificates) | client, int |
| PEM: client, int, int2, root | the same four, in file order |
| P12: client, int | client, int |
| P12: client, int2, int | client, int, int2: the others last one first |
| the same through `--proxy-cert`, and under `-k` and `--proxy-insecure` | the same |

## Decision

- In the OpenSSL build the loader keeps the other certificates of a PEM or PKCS#12 file, or of its blob, beside the
  client's own in a `ClientCertificateWithChain`, and the hand-built TLS client sends them after it in the measured
  order. They are sent as the file has them: not sorted, checked or trimmed.
- An OpenSSL-build connection with a client certificate runs on the hand-built client under `-k` too. `SslStream` sends
  the client's own certificate alone, and its certificate context would sort and trim the others.
- The Schannel build is unchanged: it presents the PKCS#12 file's certificate alone (ADR-1240).

## Consequences

- curl's HTTP/3 connections load `--cert` through the same path, so they send the chain too, on every platform.
- Not matched yet: for a file with a single certificate OpenSSL builds the rest of the chain from the trust anchors
  (`--cacert`) when it verifies the server, so real curl then also sends the issuers found there; and it refuses a PEM
  file whose second certificate does not parse with that block's own error text (exit 58 either way).
