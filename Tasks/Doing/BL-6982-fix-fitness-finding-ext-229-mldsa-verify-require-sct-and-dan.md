---
id: BL-6982
title: Fix fitness finding EXT-229: `--mldsa-verify`, `--require-sct` and `--dane` are silently skipped over HTTP/3, including when the server's own Alt-Svc moves the client there
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingConnector.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-6982 — Fix fitness finding EXT-229: `--mldsa-verify`, `--require-sct` and `--dane` are silently skipped over HTTP/3, including when the server's own Alt-Svc moves the client there

## Goal

Finding EXT-229 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl. The review lists this as a security blocker, to be fixed before any release, so its priority is High whatever its severity.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-229: `--mldsa-verify`, `--require-sct` and `--dane` are silently skipped over HTTP/3, including when the server's own Alt-Svc moves the client there

- **Severity / confidence:** High (security weakening), Confirmed. Area: certificate-check extensions.
- Set-up: Caddy 2.11.9 with an ordinary ECDSA certificate that has no SCT and no TLSA record, serving h1/h2/h3 on port P. `logs.json` is `{"version":"3","operators":[]}`.
- Repro (add `--ssl-no-revoke` on Windows):
  - a. `curl --cacert ca.pem --mldsa-verify https://localhost:P/`
  - b. `curl --cacert ca.pem --http3 --mldsa-verify https://localhost:P/`, then the same with `--require-sct logs.json` and with `--dane 127.0.0.1:53`, and with `--http3-only`
  - c. `curl --cacert ca.pem --alt-svc as.txt https://localhost:P/ -o x`, then `curl --cacert ca.pem --alt-svc as.txt --require-sct logs.json https://localhost:P/`
- Expected (help):
  - `--require-sct`: "Refuses a server certificate (exit 60) unless it carries a valid embedded Signed Certificate Timestamp"
  - `--mldsa-verify`: "Requires the server's certificate to be signed with ML-DSA"
  - `--dane`: "refuses a certificate chain they do not match (exit 60)"
- Actual: a exits 60. b and the second command of c print the body with HTTP version 3 and exit 0. Nothing in `-v` or stderr warns of it. In c the server being checked chooses to escape the check.
- Note: ADR-1016 and ADR-1126 record that a QUIC connect "passes through unchecked". The help and output never say so, and the user loses the protection asked for.
- Source: `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingConnector.cs` (`ConnectMultiplexedAsync` reports no chain).
- Acceptance: b and the second command of c exit 60, or refuse HTTP/3 and use TCP with the check applied.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] EXT-229's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-21: Backlog -> Doing. Criteria at claim: 353d0a06 be179a8f 06ae493a c271975f efc6e1b7.
