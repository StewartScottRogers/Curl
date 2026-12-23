---
id: BL-7094
title: Send --dns-over-tls lookups through the proxy given with -x, or say in the help that they connect directly
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitLibrary/DnsOverTls/DnsOverTlsResolverHook.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7094 — Send --dns-over-tls lookups through the proxy given with -x, or say in the help that they connect directly

## Goal

A `--dns-over-tls` lookup goes through the proxy the transfer's proxy options select, or the option's help says it does not.

## Context

Found by reading while fixing BL-6991 (ADR-1701), not measured: `DnsOverTlsResolverHook` builds a `TcpConnector` with no proxy, so `-x socks5://...` does not cover the lookup and the DNS server sees the client's address. No ADR or help text says so. BL-6991 fixed the same fault for Oblivious DoH: the host now lends every resolver hook `ResolverHookServices.SelectProxy`. That selector takes an `http` or `https` URL and a DNS-over-TLS server is `host:port`, so decide which URL stands for it, and whether an HTTP proxy is asked for a tunnel. A proxy that fails must never be replaced by a direct connection. `--dns-over-quic` is UDP, which an HTTP proxy cannot carry: decide it in the same ADR and say it in the help.

## Acceptance criteria

- [x] With `-x socks5://...`, the `--dns-over-tls` connection appears at the proxy and none reaches the server directly, or the help and an ADR say it connects directly.
- [x] The help of `--dns-over-quic` says what it does with a proxy.
- [x] A unit test shows that a proxy that fails leaves the name unresolved with no direct connection.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Done in the session lane, commit e9d36dd91c, ADR-1716. Cause: the hook's connector was given no proxy, so the lookup dialled the server directly.
  - Reproduced first: 9 new unit tests failed, the proxied cases dialling 192.0.2.53:853 themselves.
  - Both options now ask the host's selector for `https://<host>:<port>/`. DNS over TLS runs in a CONNECT or SOCKS tunnel, with the
    certificate checks (ADR-1703) still judging the server. DNS over QUIC goes by CONNECT-UDP or a SOCKS5 proxy's UDP ASSOCIATE; the
    Context's "an HTTP proxy cannot carry UDP" holds only for a plain CONNECT.
  - A proxy that is unusable, fails or cannot carry UDP (SOCKS4) leaves the name unresolved, exit 6, with no direct connection.
  - Built curl.exe run against stand-in proxies that drop the connection, for both options over socks5 and http, and DNS over QUIC over
    socks4: each request reached the proxy (for socks4 none was sent) and nothing reached the server. No lookup was answered through a
    real proxy; the tunnels that succeed are proven with in-memory proxies in the unit tests.
  - Fast tests: EncryptedDns 143, Console 3873, Conformance.Extended 1749 passed. Quality gates: 0 failing members.
  - Not done: `--preproxy` with an HTTP proxy for `--dns-over-quic` is refused, because the CONNECT-UDP dial skips the pre-proxy: BL-7107.
- 2026-12-22: CI run 51196836854 (93d56d56b8): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not finished yet.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 656d7046 2c11ed93 99e5bffd c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51196836854 (93d56d56b8) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
