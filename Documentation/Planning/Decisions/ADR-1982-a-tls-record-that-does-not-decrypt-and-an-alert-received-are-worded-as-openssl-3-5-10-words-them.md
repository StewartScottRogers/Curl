# ADR-1982: a TLS record that does not decrypt, and an alert received, are worded as curl 8.24.0's OpenSSL 3.5.10 words them

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7360 and BL-7095. It extends ADR-1664.

## Context

**Records.** ADR-1664 gave every record that does not decrypt one text. Measured on 2026-12-26 with `curlimages/curl:8.24.0` (OpenSSL 3.5.10),
on an x64 computer, against a server that sends one damaged record as its Finished or once connected. The damage was a record of zeros, the
last byte changed, one byte too many, or only 8 bytes:

| Cipher suite | Damage | Reason |
|---|---|---|
| TLS 1.2 AES-GCM, AES-CCM, ARIA-GCM; TLS 1.3 AES-CCM | shorter than the nonce and tag | `0A000119` `decryption failed or bad record mac` |
| the same | any other | `1C800066` `Provider routines::cipher operation failed` |
| TLS 1.2 AES-CBC with SHA-1 or SHA-256, MAC then encrypt | whole blocks, long enough for a MAC | `1C800066` `Provider routines::cipher operation failed` |
| the same | any other | `0A000119` |
| TLS 1.2 CBC with encrypt-then-MAC, and NULL | shorter than the MAC | `0A0000A0` `length too short`, and the alert is `decode_error` |
| the same | any other | `0A000119` |
| ChaCha20-Poly1305, TLS 1.3 AES-GCM, AES-CBC with SHA-384, Camellia with MAC then encrypt | every one | `0A000119` |

The reason is the same during the handshake (exit 35, `TLS connect error: ...`) and once connected (exit 56,
`OpenSSL SSL_read: ..., errno 0`). So it follows the cipher suite. It also follows the version of OpenSSL: curl 8.24.0 built with OpenSSL
4.1.1 (`i81b4u/byo-curl:8.24.0-2026121601`) says `1C800064` `Provider routines::bad decrypt` for TLS 1.3 AES-GCM and ChaCha20-Poly1305.
During the handshake Curl named the alert it sent as if the server had sent it.

**Alerts.** Before 3.5.10 OpenSSL says `sslv3 alert handshake failure` where curl 8.24.0 says `ssl/tls alert handshake failure`; the reason codes
are the same. .NET's `SslStream` on Linux passes on the text of the computer's own OpenSSL, so Curl once said either, by computer and by `-v`.
Since ADR-1878 every connection off Windows runs on the hand-built client, which says `ssl/tls alert`: in a container with OpenSSL 3.0.13 Curl gives
curl's words with and without `-v`. Only the texts `TlsFailureMessages` keeps for `SslStream` in the OpenSSL build still differed.

## Decision

- Curl's text is that of OpenSSL 3.5.10, the one in curl's own 8.24.0 image, as ADR-1664 and ADR-1672 already chose.
- The cipher that finds a record wrong reports `CipherOperationFailed` or `LengthTooShort` beside its alert. Without either,
  `bad_record_mac` is `decryption failed or bad record mac`.
- Curl says `ssl/tls alert` on every computer, and the texts kept for `SslStream` in the OpenSSL build say it too, whatever that OpenSSL says. The
  other choice, the words curl would have if it were built with that computer's OpenSSL, would make Curl's output follow the computer.

## Consequences

- OpenSSL reports AES-CBC with SHA-1 or SHA-256 this way only where it has joined code for the pair, which x64 processors with AES
  instructions have. Curl gives that text on every processor.
- RC4, 3DES and SEED suites are not in curl's OpenSSL, so there is nothing to match; they keep `decryption failed or bad record mac`.
