# ADR-1645: Windows `-V` names the 8.24.0 Schannel build's triple and library versions, and keeps WinIDN

- Status: Accepted
- Date: 2026-12-16
- Task: BL-6757 (amends ADR-0021 and ADR-1528 for the Windows version line)
- Decided by Claude under Stewart's delegation.

## Context

ADR-1641 decision 6 makes an 8.24.0 Schannel build the Windows reference, a PortableGit of Git for Windows
2.98.0-rc2 until a stable release ships one. Measured 2026-12-16 with its `ucrt64/bin/curl.exe` (Schannel; the same
build family as ADR-0018's mingw build):

```
curl 8.24.0 (x86_64-w64-mingw32) libcurl/8.24.0 Schannel zlib/1.4 brotli/1.2.1 zstd/1.6.0 libidn2/2.3.8 libpsl/0.23.3 libssh2/1.11.1 WinLDAP
Release-Date: 2026-12-09
Protocols: dict file ftp ftps gopher gophers http https imap imaps ipfs ipns ldap ldaps mqtt mqtts pop3 pop3s rtsp scp sftp smtp smtps telnet tftp ws wss
Features: alt-svc AsynchDNS brotli Debug HSTS HTTPS-proxy IDN IPv6 Kerberos Largefile libz PSL SPNEGO SSL SSPI threadsafe UnixSockets zstd
```

Curl's Windows line was `curl 8.24.0 (Windows) libcurl/8.24.0 Schannel zlib/1.3.2 WinIDN WinLDAP`, the System32 curl 8.23.0
shape with the version moved (BL-6741).

## Decision

The Windows version line is the measured line with these differences only:

- `WinIDN` stands where `libidn2/2.3.8` does, because Curl's Windows host-name mapping is WinIDN's (ADR-1553, ADR-1570,
  ADR-1607, ADR-1634).
- Protocols is the measured line, unchanged.
- Features is the measured line with `Debug` left out (the rc2 binary is a debug-enabled build, which prints a warning on
  every run and is not what a user installs), and with `HTTP2` and `HTTP3` (ADR-1274, ADR-1282) and `Unicode` (ADR-1542) added.
- No `NTLM` (ADR-1641, BL-6742) is not a difference: 8.24.0 lists none.

`%{curl_version}` and `FormatLibraryVersion` carry the same library part. Linux and macOS are unchanged.

## Consequences

`curl -V` on Windows differs from the reference only where an ADR above says so. When Git for Windows ships a stable 8.24.0,
re-measure; library versions that moved there move here.