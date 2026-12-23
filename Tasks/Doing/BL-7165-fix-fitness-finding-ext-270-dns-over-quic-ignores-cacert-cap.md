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
completed:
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

- [ ] EXT-270's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 9e395939 be179a8f 06ae493a c271975f efc6e1b7.
