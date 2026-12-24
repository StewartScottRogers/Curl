# ADR-1760: The hand-built TLS 1.2 client renegotiates at a HelloRequest

- Status: Accepted
- Date: 2026-12-22
- Decision: Decided by Claude under Stewart's delegation (BL-7070)
- Amends: [ADR-0154](ADR-0154-the-tls-1-2-client-handshake-refuses-legacy-renegotiation-ignores-hello-request-and-matches-openssls-alerts.md), point 3

## Context

ADR-0154 ignored a HelloRequest on the belief that curl never renegotiates. It does. A server that wants a client certificate for one path only
(Apache's per-directory `SSLVerifyClient`) reads the request over TLS 1.2, then asks for the certificate in a renegotiation. The OpenSSL build
sends every connection with `--cert` through the hand-built client, so such a server never got the certificate.

Measured on 2026-12-22 with curl 8.24.0 on OpenSSL 4.1.1 (Linux) against `openssl s_server -tls1_2` and its `R` command, with and without `-k`:

- curl answers the HelloRequest inside `SSL_read`, sends the certificate, and exits 0 with the response. Curl sent nothing.
- The new ClientHello offers the connection's session, names the last Finished in `renegotiation_info`, and is otherwise the TLS 1.2 half of the
  first one without ALPN.
- `-v` traces the HelloRequest and every message of the new handshake, but not the server's ChangeCipherSpec.

## Decision

- A read of `Tls12ClientStream` that takes in a HelloRequest runs a new `Tls12ClientHandshake` over the same record layer before it returns.
- Application data the server sent before its ServerHello is kept for that read, and writes wait until the handshake is over.
- The ServerHello must carry both sides' last verify data, the connection's version and, if the connection has it, the extended master secret.
- The server's chain is verified again. A stapled status is not refused, since curl looks at it once, after the first handshake.
- A HelloRequest that comes after the client's `close_notify` is ignored.

## Consequences

- A renegotiation that fails ends the read, and so the transfer, with the alert that failed it.
- The Schannel build's own `schannel:` lines for a renegotiation are not written for a connection the hand-built client carries.
- A connection without `--cert` in the OpenSSL build runs on the hand-built client too since [ADR-1878](ADR-1878-every-openssl-build-connection-runs-on-the-hand-built-tls-client.md), because `SslStream` renegotiates only with a server that sends nothing before the new ClientHello.
