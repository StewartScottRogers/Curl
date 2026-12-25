---
id: BL-7199
title: Fix fitness findings EXT-274, EXT-275: --masque template credentials in the request line, and its help
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Wire/MasqueUpgrade.cs, Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Wire/MasqueUriTemplate.cs, Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/MasqueExtension.cs, Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/CLAUDE.md, Extended/Features/Masque/Curl.Extension.Masque.UnitTests, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionDescriptionCatalogue.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7199 — Fix fitness findings EXT-274, EXT-275: --masque template credentials in the request line, and its help

## Goal

Findings EXT-274, EXT-275 from the outside fitness review of 2026-12-23T0615 no longer reproduce: Curl behaves as their acceptance checks state. They are one task because they are small and in the same area. High whatever its severity, because the review lists it as a security blocker.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### EXT-274 [Low] (new): User name and password in a `--masque` template go into the request line

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** Low, Confirmed (Win, twice)
- **Area:** `--masque`
- **Set-up:** A logging CONNECT-UDP proxy (HTTP/1.1 Upgrade over TLS) on localhost:M. An HTTP/3 server on localhost:P.
- **Repro:** `curl --cacert ca.pem --http3-only --masque "https://user:pw@localhost:M/m?h={target_host}&p={target_port}" https://localhost:P/x`
- **Expected:** `Authorization: Basic …` with no userinfo in the target, or a refusal. RFC 9110 section 4.2.4: a sender must not generate the userinfo subcomponent in a target URI.
- **Actual:** The proxy receives `GET https://user:pw@localhost:M/m?h=localhost&p=P HTTP/1.1` with no `Authorization` header. The password lands in access logs, and I found no way to log in to the proxy.
- **Likely source:** The upgrade request writer in `Extended/Features/Masque`.
- **Acceptance:** The request line has no `user:pw@`, and an `Authorization: Basic` header is present.

### EXT-275 [Low] (new): The `--masque` help does not say that only HTTP/1.1 Upgrade proxies work

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** Low, Confirmed (Win)
- **Area:** help text
- **Set-up:** None for the help. To see the effect, use Envoy as a CONNECT-UDP proxy with its HTTP/1.1 codec.
- **Repro:** `curl --extended-help all`
- **Expected:** The limit recorded in ADR-1153 appears in the help.
- **Actual:** The help says only "through an HTTP proxy". Envoy answered the upgrade with 200, and curl rightly exits 7. From its documentation, masque-go serves HTTP/3 only, so it cannot be used either.
- **Likely source:** The `masque` entry in `ExtensionDescriptionCatalogue`.
- **Acceptance:** The help entry names HTTP/1.1 Upgrade (status 101) as the only supported proxy form.

## Acceptance criteria

- [x] EXT-274's acceptance check holds on the platforms it names.
- [x] EXT-275's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in the commit "fix(masque): BL-7199 ...". Cause: `MasqueUpgrade.BuildRequest` wrote `Uri.AbsoluteUri`, userinfo included. It now sends
  `Authorization: Basic` and leaves userinfo out of the request line; refused-template messages no longer echo it either. The help entry lives in
  `MasqueExtension.Description`, not in `ExtensionDescriptionCatalogue`, so `touches` was widened.
- Measured on Windows with the built curl and a loopback listener (`http` template, `--http3-only -v`, proxy answering 407): no userinfo in the request
  line or `-v` output, header present, exit 7. Not run on Linux; the code has no platform branch.
- Tests: Masque 140, Composition 90, Conformance.Extended 1751 (1 skipped). Masque gates: 0 failing members.
## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 1a11b0c9 527bae6b be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51419656356 passed
