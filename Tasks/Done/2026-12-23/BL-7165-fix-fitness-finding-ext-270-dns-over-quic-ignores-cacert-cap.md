---
id: BL-7165
title: Fix fitness finding EXT-270: `--dns-over-quic` ignores `--cacert`, `--capath` and `-k`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitLibrary/DnsOverQuic/DnsOverQuicResolverHook.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7165 — Fix fitness finding EXT-270: `--dns-over-quic` ignores `--cacert`, `--capath` and `-k`

## Goal

Finding EXT-270 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states. High whatever its severity, because the review lists it as a security blocker.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-270 [Medium] (new): `--dns-over-quic` ignores `--cacert`, `--capath` and `-k`

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** Medium, Confirmed (Win, Lin)
- **Area:** encrypted DNS
- **Set-up:** A DoT and DoQ server on localhost:P with a certificate from `ca.pem`, resolving `a.test` to 127.0.0.1. An HTTP server on H.
- **Repro:**
  1. `curl --cacert ca.pem --dns-over-quic localhost:P http://a.test:H/`
  2. `curl -k --dns-over-quic 127.0.0.1:P http://a.test:H/`
  3. `curl --cacert ca.pem --dns-over-quic dns.adguard-dns.com http://example.com/`
- **Expected:** 1 and 2 succeed, and 3 fails, as with `--dns-over-tls`. That option's help says "its certificate is verified with --cacert/--capath". The `--dns-over-quic` help says nothing about trust.
- **Actual:** 1 and 2 give `curl: (6) Could not resolve host: a.test`, with no reason even under `-v`. 3 succeeds with 200, trusting public roots the user replaced. The `--dns-over-tls` controls give success for 1 and exit 6 for 3.
- **Likely source:** `Extended/Features/EncryptedDns/…/DnsOverQuic/DnsOverQuicResolverHook.cs`, `ServerJudgeUnder` uses `new TlsClientOptions()`.
- **Acceptance:** 1 and 2 return the page. 3 exits 6 and names the untrusted certificate.

## Acceptance criteria

- [x] EXT-270's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `DnsOverQuicResolverHook` built its certificate check with default `TlsClientOptions`; only the DNS-over-TLS activator read `ExtensionOptionValues.TlsTrust`. Both now use one mapping (ADR-1810). A refused certificate is `DnsLookupFailure.DnsOverQuicCertificateNotTrusted`, so the exit 6 message names it.
- Measured end to end on Linux only (the published `linux-x64` curl in WSL, against the real `dns.adguard-dns.com`): with no trust option, and with `--cacert` naming the system bundle, 200; with `--cacert` naming a private CA, exit 6, `Could not resolve host: example.com (DNS-over-QUIC server certificate not trusted)`; with that and `-k`, 200; `-k` with the server given as `94.140.14.14`, 200.
- Not measured: Windows end to end (this session was not permitted to run the built Windows binary; the unit tests ran there), and a server trusted only through a private `--cacert`, which no server on Linux here could present. The first criterion stays unticked for that. On Windows a private CA that publishes no revocation list needs `--ssl-no-revoke`, as `--dns-over-tls` does (ADR-1353).
- Tests: EncryptedDns 149, Networking 6568, Extended conformance 1751, Composition 90, Console 3913, all passed. Gates: 0 failing members in both changed libraries.
- 2026-12-23, lane 6: the repros have not been run with a built Windows curl.exe; that waits for a decision on lanes running the built binary. Throwaway mock servers are `handoff/doq.cs` (`doq <port> <dir>` writes ca.pem and other-ca.pem, keys stay in memory) and `handoff/web.cs` (`web <port> <log> h1`) on branch `lane-work/lane-6`. Repro 3 as written reaches a public server; `--cacert other-ca.pem` against the loopback server is a loopback stand-in. WSL had no libmsquic, so no Linux DoQ server there.

- 2026-12-23, lane 1: the check run with the built curl, holding on Windows and Linux; it needed BL-7266's fix (a `localhost` server on `127.0.0.1` only was never reached). Servers were local: the finding's public server (repro 3) is stood in for by `--cacert other-ca.pem` against the loopback one.
  - Windows (`dotnet run --no-build --project Hosts/Curl/Curl.Console/Curl.Console.csproj --`, server `doq.cs` from `lane-work/lane-6` extended with DoT and with a CRL its certificate names): `--cacert ca.pem --dns-over-quic localhost:P http://a.test:H/` and `-k --dns-over-quic 127.0.0.1:P` printed the page, exit 0; `--cacert other-ca.pem --ssl-no-revoke` gave exit 6, `(DNS-over-QUIC server certificate not trusted)`. With a CA that publishes no CRL the first command needs `--ssl-no-revoke`, exactly as `--dns-over-tls` does (ADR-1353).
  - Linux (published `linux-x64`, `curlreview/routedns:1` as the server, containers of this lane's own, removed afterwards): `--cacert ca.pem ... localhost:P` and `-k ... 127.0.0.1:P` printed the page, exit 0; `--cacert other-ca.pem` gave exit 6 naming the untrusted certificate.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 9e395939 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
