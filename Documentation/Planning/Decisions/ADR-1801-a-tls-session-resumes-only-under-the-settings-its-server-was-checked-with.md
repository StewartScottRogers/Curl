# ADR-1801: A TLS session resumes only under the settings its server was checked with

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7149, STD-591)
- Amends: [ADR-0319](ADR-0319-ssl-sessions-loads-and-saves-curls-session-file-through-the-hand-built-client.md) (the peer key) and
  [ADR-0860](ADR-0860-tls-sessions-resume-only-between-matching-verification-settings.md) (the settings compared)

## Context

A resumed TLS 1.3 handshake carries no certificate and no signature, so no check of either runs. The peer key of
`TlsSessionCache` named `-k`, `--cert-status`, the `--cacert` path and the client certificate, and nothing else. A `--ssl-sessions` file
made without `--pinnedpubkey`, `--crlfile` or `@SECLEVEL=` was therefore resumed with them, and the check they ask for never ran.

curl's own `Curl_ssl_peer_key_make` names the ciphers, curves, CA path and CRL file too. curl has the pin compared after every
handshake with the certificate the session holds; it does not notice a file whose contents changed.

## Decision

- `TlsSessionVerificationKey.Of` writes every setting that decides whether the server is accepted, or which client certificate is
  sent, as one text. The hand-built client's `TlsSessionCache.PeerKey` and `SslStream`'s `SslStreamSessionPartitions` both use it, so
  there is one list to keep. A connection whose text differs makes a full handshake, whose checks all run.
- A file counts by its path and by the SHA-256 of its contents: a `--crlfile` replaced in place by a newer one ends the sessions made
  under the old one. So does a changed `--cacert`, `--capath`, `--cert` or pinned key file.
- When it cannot be told whether a file is unchanged (it cannot be read again, as a pipe cannot), it is taken as changed: nothing resumes.
- The CA file is the one in force, `CURL_CA_BUNDLE` and the built-in bundle included, not only the option.
- A session whose server certificate is out of its dates, missing or unreadable is not offered, except under `-k`.
- The key ends in `:IMPL-Curl/2:G`. Sessions an earlier Curl wrote are kept in the file and never offered, since what they were
  checked against is not recorded.

## Consequences

- An unchanged second command still resumes, as does one that differs only in settings no check depends on (`--pass`, `--no-alpn`, `--ech`).
- A resumed session is still trusted for as long as its ticket lives, seven days at most, without asking again whether the system's
  trust store has changed, whether another certificate of the chain has expired, or, in the Schannel build, whether a certificate has been revoked
  online since. That is what resumption means in RFC 8446 section 2.2, and in curl; `--no-sessionid` turns it off.
- Whoever can write the session file can plant a session of their own, as with curl's: the file must be as private as a key.
