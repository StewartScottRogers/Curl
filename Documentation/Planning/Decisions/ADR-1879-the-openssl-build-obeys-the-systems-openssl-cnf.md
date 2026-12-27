# ADR-1879: The OpenSSL build obeys the system's openssl.cnf

- Status: Accepted
- Date: 2026-12-24
- Decision: Decided by Claude under Stewart's delegation (BL-7301)
- Amends: [ADR-1878](ADR-1878-every-openssl-build-connection-runs-on-the-hand-built-tls-client.md) (the hand-built client no longer ignores the file),
  [ADR-1684](ADR-1684-the-openssl-build-holds-the-servers-chain-to-openssls-security-level.md) (the level can come from the file, and then holds over HTTP/3 too) and
  [ADR-1801](ADR-1801-a-tls-session-resumes-only-under-the-settings-its-server-was-checked-with.md) (the session key names the policy)

## Context

An administrator holds every OpenSSL program of a Linux system to a policy in `openssl.cnf`: `openssl_conf` names an init section, its `ssl_conf`
an SSL section, and that one's `system_default` the commands OpenSSL applies to each `SSL_CTX`. curl obeys it. Curl's hand-built client,
which carries every connection off Windows, never read the file, so Curl accepted a certificate or a cipher the administrator had forbidden.

Measured with curl 8.24.0 on OpenSSL 3.5.10, `OPENSSL_CONF` naming about 60 small files, against OpenSSL 3.5.9 `s_server`s:

- `CipherString` (with `@SECLEVEL=`), `Ciphersuites`, `Groups` or `Curves`, and `SignatureAlgorithms` hold. `MinProtocol`, `MaxProtocol` and
  `Options = -SessionTicket` change nothing, because curl sets its own.
- `--ciphers` replaces the file's list and keeps its level unless it names one; `--tls13-ciphers`, `--curves` and `--sigalgs` replace theirs.
- An unknown command, or a value OpenSSL cannot use, is passed over and leaves what was set. A list may end empty, which is
  `no ciphers available` (exit 35) when the highest version offered has no suite left.
- A line that does not parse, a variable without a value, a module before `ssl_conf` that is unknown or names no section, and an SSL
  section with any entry that names no section each leave no policy at all.

## Decision

- `OpenSslConfigurationFile` reads the file as OpenSSL's `CONF` does and `OpenSslSystemPolicy` takes from it the five commands above. The OpenSSL
  build reads it once, from `OPENSSL_CONF` or else the first of the files the OpenSSL of Debian, Fedora, Alpine or Homebrew reads.
- `TlsClientOptions.SystemPolicy` carries it to TCP and QUIC handshakes; an option replaces the list it names, as measured.
- `TlsSessionVerificationKey` names the policy, so a session received before a policy was tightened is not offered after it. A file that only spells out
  OpenSSL's own level and lists, as Ubuntu's does, sets nothing and changes no key.
- The Schannel build reads nothing.

## Consequences

- A loosened file works too: `@SECLEVEL=1` accepts the weaker certificates curl then accepts.
- Not measured: a policy over HTTP/3 (the reference curl has none; OpenSSL applies it to every `SSL_CTX`), and macOS, where Homebrew's paths are used.
- Not read: `Options = UnsafeLegacyServerConnect` and the other `Options` (BL-7310), and Red Hat's `rh-allow-sha1-signatures`.
- Fedora and AlmaLinux 10 write such a policy by default, so there Curl now offers that system's suites, groups and signature algorithms, as its curl does.
  Their lists mark names with `?`, which `--sigalgs` now takes too: an unknown name after it is passed over.
- A failing module is recognised by its missing section only. One that fails for another reason stops OpenSSL and not Curl, which then holds to the policy: the stricter answer.

## Alternatives considered

- **Hand the file to `SslStream`.** No Linux connection runs on it (ADR-1878), and .NET replaces the cipher list anyway. Rejected.
- **Read `CipherString` only.** The other lists were ignored just as silently. Rejected.

## Amendment (BL-7310, 2026-12-27)

Decided by Claude under Stewart's delegation. `Options` is read too, for the two names that let a connection's first TLS 1.2
handshake go on with a server that sends no `renegotiation_info`: `UnsafeLegacyServerConnect` and `UnsafeLegacyRenegotiation`.
Measured with curl 8.24.0 on OpenSSL 3.5.10 against `gnutls-serv` with `%DISABLE_SAFE_RENEGOTIATION`: without them exit 35
`unsafe legacy renegotiation disabled`, with either exit 0. The value is a comma-separated list, each name in any case with `+`,
`-` or nothing before it; the first name a client does not take (unknown, empty, or one of a server's such as `ServerPreference`)
ends the list, and those before it stand. A renegotiation without the extension is still refused: that was not measured. The two
are part of the TLS session key.
