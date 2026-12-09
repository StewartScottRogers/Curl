# ADR-1589: Windows offers ssh-ed25519 after the RSA host keys

- Status: Accepted; supersedes ADR-1273 for the Windows preset
- Date: 2026-12-09
- Decided by Claude under Stewart's delegation (BL-6604, Surly bug report 2026-12-09T1223 finding 1).

## Context

`SshAlgorithmPreferences.WindowsReference` was curl 8.21.0's mingw build (libssh2 1.11.1 on
WinCNG) byte for byte, whose host-key list is RSA only (ADR-0122). ADR-1273 kept it so. Surly
then found that `curl -k -u alice:s3cret scp://127.0.0.1:<p>/a.txt` against a server whose only
host key is Ed25519 fails on Windows with `curl: (2) Failure establishing ssh session: -5,
Unable to exchange encryption keys`, while C curl 8.18.0 (libssh2 1.11.1 on OpenSSL) and
OpenSSH reach it. Ed25519 is `ssh-keygen`'s default key type and new OpenSSH servers' default
host key, so many real servers have nothing else. The hand-built Ed25519 verifier already
serves the OpenSSL preset.

## Decision

The Windows preset's host-key list is the measured WinCNG list followed by
`ssh-ed25519,ssh-ed25519-cert-v01@openssh.com`. Every other Windows list (key exchange,
ciphers, MACs, group-exchange sizes, the `WinCNG` backend line) stays as measured.

The two names go **last**, not where libssh2 1.11.1 places them on OpenSSL (before the RSA
names): the client's order picks the host key (RFC 4253 section 7.1), so putting them first
would make every Windows connection to a server with both an RSA and an Ed25519 key agree
Ed25519 where the Windows curl agrees RSA, and a `--hostpubsha256` or `--hostpubmd5` pin of the
RSA key, or a `known_hosts` written by the Windows curl, would stop matching. Last, they change
nothing for any server the WinCNG build reaches, and reach the servers it cannot.

A `known_hosts` entry of type `ssh-ed25519` for the host now narrows the Windows list to
`ssh-ed25519` instead of failing with exit 79, consistent with being able to agree it.

## Consequences

- On Windows an Ed25519-only server is reached, as on Linux and macOS.
- The Windows `KEXINIT` is 45 bytes longer than the measured one (1117 bytes, not 1072).
- An ECDSA-only server still fails on Windows with exit 2, as the WinCNG build does.
