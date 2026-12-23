# ADR-1713: `%{certs}` and `%{num_certs}` come from the transfer's own handshake, including one refused after it

- **Status:** Accepted
- **Extended to HTTP/3 by:** BL-7102. Over QUIC both builds list what the server sent when the name, the pin or the stapled status is
  refused after the handshake, and nothing for a chain refused inside it (measured with curl 8.24.0 on Windows and Linux).
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7000 (STD-529).

## Context

ADR-0054 filled `TransferReport.PeerCertificates` from the connection the transfer ran on. So a second URL on a reused
connection printed the first one's certificates, FTP over TLS printed none, and a refused certificate printed none.

Measured with curl 8.24.0 (`curlimages/curl:8.24.0`, OpenSSL) against nginx and vsftpd serving a leaf and an
intermediate, `%{num_certs}` is:

| Case | curl |
| --- | --- |
| Second URL on a reused connection | `0` |
| `-L` redirect on the reused connection, or from `https` to `http` | `2` (the earlier handshake's) |
| FTP with `--ssl-reqd`, with or without a data connection | `2` |
| Second FTP URL on the kept control connection | `0` |
| Certificate for another name, wrong `--pinnedpubkey`, `--cert-status` with nothing stapled | `2` |
| Chain not verified (`unable to get local issuer certificate`), bad `--cacert` | `0` |

## Decision

- The certificates are those of a handshake the transfer itself made. A reused connection adds none; a transfer's later
  attempts and redirect hops keep the last handshake's until another replaces them.
- FTP reports the control connection's handshake, implicit or `AUTH`'s; a data connection's adds nothing.
- A failed connect's `ConnectResult.PeerCertificates` is filled by the OpenSSL build for a refusal made after the
  handshake: the host name, the pinned public key and `--cert-status`. A chain refused inside the handshake and every
  other failure list none. The Schannel build lists none on failure, as ADR-0054 had it.
- `ConnectResult.PeerCertificates` of a reused connection is unchanged: the certificate check hooks (ADR-1682) and the
  channel binding read it.

## Consequences

`gophers://`, `ldaps://`, `mqtts://` and `wss://` set no certificates on any result, and a refused QUIC connect carries
none; those are filed as their own tasks.
