# ADR-1877: A TLS session is offered again in its run, only to the same server by the same route

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7247)
- Amends: [ADR-1801](ADR-1801-a-tls-session-resumes-only-under-the-settings-its-server-was-checked-with.md) (the peer key names more),
  [ADR-0860](ADR-0860-tls-sessions-resume-only-between-matching-verification-settings.md) (so does `SslStream`'s partition) and
  [ADR-0330](ADR-0330-no-sessionid-and-ssl-allow-beast-run-on-the-hand-built-client-which-resumes-by-default.md) (its first point is now true)

## Context

`TlsSessionCache` kept a reader of each connection's received tickets and read them only to write the `--ssl-sessions` file. A new
connection was offered the file's sessions alone, so no transfer resumed a session an earlier transfer of the same command had received.

Making it do so uses the peer key far more often, and the key named `host:port` of the machine the socket goes to. Through a proxy that is the
proxy's port, and over a Unix domain socket always 443, so two servers on one host could share a key. `SslStreamSessionPartitions`, which
decides whether `SslStream` may use the system's own session cache, named no port at all.

curl 8.24.0's key (`lib/vtls/vtls_scache.c`) is `scheme:host:port` of the URL, then the TLS versions, the ciphers, the curves, the trust
settings and the client certificate; the host and port really dialled count only under `-k`. Measured on Linux against nginx 1.30.8
(TLS 1.3, one ticket key on two ports), two URLs or `--next` groups per command, each on its own connection:

| Second transfer | curl 8.24.0 |
| --- | --- |
| same server and options; the same name again after another; the same `--cert` both times | resumes |
| through a proxy after a direct one; through another proxy | resumes |
| `--connect-to` another address, server verified | resumes |
| another port or name; another origin port through one proxy | full handshake |
| `-k` added or removed; another `--cacert`; `--capath`, `--pinnedpubkey`, `--cert`, `--curves`, `--tls13-ciphers` or `--tlsv1.3` added | full handshake |
| `--connect-to` another address under `-k` | full handshake |
| `--no-sessionid` | full handshake |
| `-Z` with one transfer at a time | resumes |
| `-Z` with all three started at once | full handshakes: no ticket has arrived yet |

## Decision

- Each ticket goes into the cache as it arrives, and the next connection to the same peer takes the oldest one held, as curl does. A peer
  holds two at most, and a TLS 1.3 ticket is offered once.
- A connection carries a `TlsSessionPeer`: the scheme, host and port of the URL, the route (each proxy, or the Unix domain socket), and the
  address dialled instead. `TcpConnector` names it, the pool keeps it, and a STARTTLS upgrade or an FTP data connection reads it from there. A
  connection whose peer is not known neither offers nor keeps a session.
- The key is that peer, the name the certificate is checked against where it is another, and `TlsSessionVerificationKey.Of`, which now names the
  TLS version range and `--ca-native` too. The dialled address counts only under `-k`, as in curl. `SslStreamSessionPartitions` uses the same text.
- **The route always counts, which is stricter than curl.** A session received through one proxy is never offered through another, nor directly.
  The ticket would let the two networks link the transfers, and the cost of leaving it out is one full handshake. A script sees the difference only in
  `%{num_certs}`, `%{certs}`, `%{tls_earlydata}` and `-v`.
- When a server's certificate or its stapled status is refused, every session held for that peer is dropped, and `--cert-status` offers none, both as in curl.
- The key ends in `:IMPL-Curl/3:G`. A session file an earlier Curl wrote is read and kept, and none of its sessions is offered.
- One lock guards the cache: `-Z` transfers and the threads of a libcurl share use it at once.

## Consequences

- `%{num_certs}` is 0 and `%{certs}` empty for a resumed transfer, as in curl.
- Since BL-7291 the cache also holds one session of TLS 1.2 or below per peer, under the same key and conditions, and offers it as often as curl does. It is
  offered for two hours from its full handshake at most, as OpenSSL keeps one, or for its ticket's shorter lifetime; resuming it makes it no younger.
  It is never written to a `--ssl-sessions` file: what curl writes for one is not measured.
- A handshake with an HTTPS proxy keeps and offers sessions too since [ADR-1916](ADR-1916-an-https-proxys-tls-session-is-offered-again-in-its-run.md) (BL-7289).
- A Linux transfer on `SslStream` made a full handshake each time. Since [ADR-1878](ADR-1878-every-openssl-build-connection-runs-on-the-hand-built-tls-client.md) none runs on it, so each resumes as above.

## Alternatives considered

- **Leave the route out, as curl does.** Two proxies are often used to keep two transfers apart. Rejected.
- **Read the peer from the socket's address.** That is what gave two servers behind one proxy the same key. Rejected.
