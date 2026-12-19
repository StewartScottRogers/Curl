# ADR-1663: Windows offers the OpenSSL libssh2 algorithms, like every platform

- Status: Accepted; supersedes ADR-1589 and ADR-1273 for what the console selects on Windows
- Date: 2026-12-18
- Decided by Claude under Stewart's delegation (BL-6889, fitness finding STD-483).

## Context

The console picked `SshAlgorithmPreferences.WindowsReference` on Windows: the list of Git for
Windows curl (libssh2 1.11.1 on WinCNG), with no ECDSA host key and RSA before Ed25519. The
reference build is now the official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`), whose
libssh2 uses the OpenSSL-compatible backend (`-v`: `libssh2 cryptography backend: openssl
compatible`). Against a server whose ECDSA key is in known_hosts or `--hostpubsha256`, that build
succeeds; Curl on Windows failed with exit 79 (`libssh2 method 'ecdsa-sha2-nistp256' failed`) or
agreed the RSA key and failed the pin with exit 60.

## Decision

`EngineComposition.SshAlgorithmPreferencesFor()` returns `OpenSslReference` on every platform,
and the `-v` line names `OpenSSL` everywhere. `WindowsReference` stays in `Curl.Ssh.UnitLibrary`,
described as the WinCNG list of Git for Windows curl, selected by nothing in the console; its
tests keep pinning the WinCNG behaviour.

## Consequences

Windows now offers ECDSA host keys first, reads Ed25519 and ECDSA `--key` files and sends
`ssh-rsa` certificate upgrades as the OpenSSL build does. The Windows `-v` lines of
`CurlCompositionSshVerboseTests` are the OpenSSL ones. The conformance stand-in sshd on Windows
still serves its RSA keys, which the OpenSSL list also accepts.
