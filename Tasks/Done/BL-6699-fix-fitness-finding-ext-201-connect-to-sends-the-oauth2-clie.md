---
id: BL-6699
title: Fix fitness finding EXT-201: --connect-to sends the OAuth2 client secret over plain http to a non-loopback host, bypassing the loopback-only exception
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2Configuration.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Curl.Extension.OAuth2.UnitLibrary.csproj, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitTests/FitnessExt201Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6699 â€” Fix fitness finding EXT-201: --connect-to sends the OAuth2 client secret over plain http to a non-loopback host, bypassing the loopback-only exception

## Goal

EXT-201 from the outside fitness review of 2026-12-10T2143 no longer reproduces: --connect-to sends the OAuth2 client secret over plain http to a non-loopback host, bypassing the loopback-only exception. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows ×2, Linux ×2; re-verified by the orchestrator) · **Area:** `--oauth2-client-credentials`, `--oauth2-device`, `--oauth2-client-secret`
- **Security:** leaks credentials — the client secret goes in clear text to a host that is not loopback.
- **Setup:** a TCP listener on a non-loopback address of the machine (a LAN or WSL adapter IP, `<IP>`), port 27030, that prints what it receives:
  `python3 -c "import socket;s=socket.socket();s.bind(('0.0.0.0',27030));s.listen(1);c,a=s.accept();print(c.recv(4000).decode())"`
- **Repro:** `curl -sS --connect-to 127.0.0.9:27098:<IP>:27030 --oauth2-client-credentials http://127.0.0.9:27098/token --oauth2-client-id offhost --oauth2-client-secret OFFHOSTSECRET http://127.0.0.1:27012/echo`
- **Expected:** ADR-1563 allows plain `http` with a secret only for a loopback IP literal because "such a request never leaves the machine", and refuses `localhost` because "`--resolve` or the resolver can send it anywhere". `--connect-to` sends it elsewhere in the same way. The command should exit 2 with `--oauth2-client-credentials needs an https URL when a client secret is sent, …` (as `http://<IP>:27030/token` and `http://localhost:…/token` already do), or the exception should require that the connection really goes to loopback.
- **Actual:** the listener on `<IP>` receives `POST /token HTTP/1.1`, `Host: 127.0.0.9:27098`, `Authorization: Basic b2ZmaG9zdDpPRkZIT1NUU0VDUkVU` (`offhost:OFFHOSTSECRET`) and `grant_type=client_credentials`. The transfer fails only because the listener sends no valid token; against a real server it would succeed.
- **Likely location:** `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2Configuration.cs`, `IsLoopbackAddressLiteral(endpoint)` (around line 102): it checks only the URL host. Also refuse when a `--connect-to` entry (or `--resolve` entry) matches the endpoint's host and port and its target is not a loopback literal.
- **Acceptance check:** the repro exits 2 with the "needs an https URL" message and the listener receives nothing; `--oauth2-client-credentials http://127.0.0.1:<p>/token` without `--connect-to` still works.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Root cause: the loopback exception (ADR-1563) checked only the URL host, while the OAuth2 token request dials through curl's connector, which applies `--connect-to` and `--resolve`. The check now maps the endpoint with Curl.Networking's own `ConnectToMappings` and `ResolveOverrides` (the OAuth2 extension now references Curl.Networking, as ObliviousDoh does) and accepts plain http with a secret only when the destination is a loopback IP literal or every pinned address is loopback. ADR-1613.
- `FitnessExt201Tests` pins the repro (connect-to to a non-loopback IP, to `localhost`, to an IPv6 address, a malformed destination, `--resolve` off loopback, connect-to then resolve, the device URL) and the accepted cases. OAuth2 tests 251 pass, Conformance.Extended 1739 pass; Measure-CodeQuality on Curl.Extension.OAuth2.UnitLibrary: 0 failing members.
- Not covered: a forward proxy (`-x http://...`) also carries the token request off the machine in cleartext; `ExtensionOptionValues` does not carry proxy settings, so that would be a separate change.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. OAuth2 loopback exception now follows --connect-to and --resolve (ADR-1613); FitnessExt201Tests pins it; gates clean.
