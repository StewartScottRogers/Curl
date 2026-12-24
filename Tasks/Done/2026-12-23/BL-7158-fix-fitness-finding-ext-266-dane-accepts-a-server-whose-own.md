---
id: BL-7158
title: Fix fitness finding EXT-266: `--dane` accepts a server whose own chain does not match, if it also sends an unrelated certificate
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Dane/Curl.Extension.Dane.UnitLibrary/Tlsa/TlsaCertificateMatcher.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7158 — Fix fitness finding EXT-266: `--dane` accepts a server whose own chain does not match, if it also sends an unrelated certificate

## Goal

Finding EXT-266 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-266 [High] (new): `--dane` accepts a server whose own chain does not match, if it also sends an unrelated certificate

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** High, Confirmed (Win; Lin twice; two sites)
- **Area:** `--dane`, TLSA usages 2 (DANE-TA) and 0 (PKIX-TA)
- **Set-up:**
  1. Make a private CA (`ca.pem`) and a leaf for `ripe.net` issued by it.
  2. Run a TLS server on 127.0.0.1:P1 that sends only that leaf.
  3. Run a second on 127.0.0.1:P2 that sends the same leaf followed by the intermediate certificates of the real ripe.net (from `openssl s_client -showcerts`).
- **Repro:** `curl --cacert ca.pem --dane 1.1.1.1 --connect-to ripe.net:443:127.0.0.1:P2 https://ripe.net/` (on Windows add `--ssl-no-revoke`)
- **Expected:** Exit 60. RFC 7671 section 5.2 and RFC 6698 section 2.1.1 require the matched trust anchor to be in the certification path of the server's certificate. The port's help says it "refuses a certificate chain they do not match (exit 60)".
- **Actual:** The impostor's body, exit 0. The control on P1 gives `curl: (60) DANE: no TLSA record of _443._tcp.ripe.net matches the server's certificate chain`. The same happens for internet.nl. Anyone holding a certificate from any trusted CA defeats DANE for such a domain.
- **Likely source:** `Extended/Features/Dane/Curl.Extension.Dane.UnitLibrary/Tlsa/TlsaCertificateMatcher.cs`. `CandidatesFor` uses `chain.Skip(1)`, which is every extra certificate sent. ADR-1128 assumes the path was already checked.
- **Acceptance:** The repro exits 60, and `curl --dane 1.1.1.1 https://ripe.net/` still succeeds.
- **Second check by the orchestrator:** reproduced on Windows and Linux with a control: the leaf alone exits 60, the leaf plus the real intermediates is accepted.

## Acceptance criteria

- [x] EXT-266's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: a trust anchor record (usage 0 or 2) was compared with every certificate sent after the server's own. It is now compared only with those that issued it: name, signature, CA flag, `keyCertSign`, path length and dates, in whatever order they were sent (ADR-1803, amends ADR-1128). Name constraints on the sent path are not checked.

Run with the built curl against `openssl s_server` on loopback, with real DNSSEC answers from 1.1.1.1. An impostor certificate for ripe.net alone: 60. The same with ripe.net's real intermediates appended: 200 before, 60 now, on Linux and Windows. For internet.nl the same on Linux. `curl --dane 1.1.1.1` to the real https://ripe.net/ succeeds on both platforms, and to https://internet.nl/ on Linux (the resolver gave no usable answer on two earlier tries, one of them with the old build).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 54587fe5 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51389200858 passed
