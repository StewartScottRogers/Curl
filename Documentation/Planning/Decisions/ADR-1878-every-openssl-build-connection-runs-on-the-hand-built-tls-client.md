# ADR-1878: Every OpenSSL-build connection runs on the hand-built TLS client

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7274, STD-593)
- Amends: [ADR-0140](ADR-0140-the-hand-built-tls-client-runs-quic-always-and-tcp-only-where-sslstream-cannot.md) (its routing rule now holds for the
  Schannel build only) and [ADR-0985](ADR-0985-the-openssl-builds-traced-handshakes-run-on-the-hand-built-client.md) (its first option is taken)

## Context

A plain HTTPS GET on Linux failed with exit 56, `unexpected record`, against `openssl s_server -www -tls1_2` and its `/reneg` path. curl 8.24.0
answers 200. So did Curl with `-v` or `--cert`, which run on the hand-built client.

The server sends its HelloRequest and then the response at once, before it reads the new ClientHello. curl reads with `SSL_read`, and OpenSSL
lets application data through during a renegotiation it starts there. `SslStream` answers the HelloRequest with `SSL_do_handshake`, which refuses
that data. A small .NET 10 program with nothing but an `SslStream` fails the same way, read synchronously or not, with resumption off, held to
TLS 1.2, and with one suite; `SslStream` has no setting left to change. A server that waits for the ClientHello, such as Apache 2.4.71 with
`SSLVerifyClient` on one path, already worked.

The request has been sent when the HelloRequest arrives, so a second attempt on another client could repeat a POST. The client must be
chosen before the handshake, when nobody knows whether the server will renegotiate.

ADR-0985 left this routing open until it could be measured on Linux. Measured now, curl 8.24.0 against Curl on each client, in Linux containers:

| Servers and options | hand-built client | `SslStream` |
| --- | --- | --- |
| 21 `s_server` set-ups (key types, wrong name, expired, self-signed, suites, groups, TLS 1.1 to 1.3, a required client certificate), each with `--cacert` and `-k`, and 16 option sets | differs in 2: `%{ssl_verify_result}` after a TLS 1.2 server refuses a missing client certificate (corrected here) | fails where the server takes only X25519MLKEM768; resumes no session |
| nginx: HTTP/2, 20 MB each way, redirects, ranges, reuse, `-Z`, `--limit-rate`, `-I`, a required client certificate | same results | same results |
| An HTTPS proxy: forwarded, tunnelled, unverified, `--proxy-insecure`, a refused CONNECT | same results | same results |

## Decision

- In the OpenSSL build `TlsClientRouting` chooses the hand-built client for every connection, to a server or an HTTPS proxy. The rows for
  `-v`, `--cert` and `@SECLEVEL` stay ahead of the new one, because the diagnostic log names the most specific reason.
- The Schannel build is unchanged: `SslStream` unless a row of ADR-0140's table holds.
- Renegotiation is protected as in curl, which leaves OpenSSL's defaults: only a server that proves the same connection through
  `renegotiation_info` may renegotiate (ADR-0154, ADR-1760).
- The TLS 1.2 client sends each handshake flight in one write, as OpenSSL does. Sent message by message, a server that refused the first one
  could reset the connection before its alert was read: `Recv failure: Connection reset by peer` came in 1 of 25 runs against Apache, and in none
  of 110 afterwards.
- When the server ends a handshake, the OpenSSL build's `%{ssl_verify_result}` is 1 even if the certificate had been judged, as in curl.

## Consequences

- A plain Linux transfer resumes TLS 1.3 sessions within a run (ADR-1877), which it did not on `SslStream` (BL-7290).
- `SslStream` read some of the machine's `openssl.cnf`. The hand-built client did not until
  [ADR-1879](ADR-1879-the-openssl-build-obeys-the-systems-openssl-cnf.md).
- macOS follows the same rule and was not measured, because no macOS computer was at hand.
- An extension that builds its own `SslStreamTlsProvider`, such as DANE, still uses it on every platform.

## Alternatives considered

- **Route only version ranges that include TLS 1.2.** Enough for renegotiation, but `--tlsv1.3` would then still resume nothing and offer other
  groups than curl. Rejected.
- **Retry on the hand-built client after the failure.** It could send a request twice. Rejected.
