---
id: BL-7108
title: Send NTLM's Type 1 a second time when --anyauth or --proxy-anyauth picked NTLM and a bare NTLM comes back
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/NtlmHttpAuthenticator.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthorizationRetry.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7108 — Send NTLM's Type 1 a second time when --anyauth or --proxy-anyauth picked NTLM and a bare NTLM comes back

## Goal

After `--anyauth` or `--proxy-anyauth` picks NTLM from a first challenge, a bare `NTLM` answering its Type 1 draws a second Type 1, as in curl, and only the next bare `NTLM` ends the handshake.

## Context

Found by BL-7003. Measured on Windows with Git for Windows curl 8.22.0 (Schannel) and `Record-CurlExchange.ps1`, the server answering every request with a bare `NTLM` challenge and `Content-Length: 0`:

- CONNECT with `--proxy-anyauth -U u:p`, kept open and with `Connection: close`: no credential, Type 1, Type 1, then `NTLM handshake failure (internal error)`, `NTLM authentication problem, ignoring.` and exit 7.
- Origin with `--anyauth -u u:p`: no credential, Type 1, Type 1, then the same two lines.
- With a chunked body that never ends on the 407 to the first Type 1, curl reads it (exit 28), since it goes on to answer that 407.

Curl gives up on the bare `NTLM` to the first Type 1: `NtlmHttpAuthenticator.CreateAuthorizationAsync` sends Type 1 again only when the first was sent before any challenge. For CONNECT this is pinned by `ConnectAsync_WithProxyAnyAuth_WhenTheRedialledType1DrawsABareNtlm407_FailsWithThe407` (`TcpConnectorProxyRedialTests.cs`), whose expectation this measurement contradicts, and a test in `TcpConnectorTests.ProxyNtlmAndNegotiate.cs`. For the origin it was only read in the code. curl feeds a challenge to its NTLM state only once NTLM is the picked scheme, so the challenge that made it pick NTLM does not count. The forward proxy's 407 was not measured.

## Acceptance criteria

- [ ] With `--proxy-anyauth`, a CONNECT whose Type 1 answered a challenge and drew a bare `NTLM` sends Type 1 once more, on the same connection or a redialled one, and gives up on the next bare `NTLM`; focused tests in `Curl.Networking.UnitTests` pin it.
- [ ] The same holds for `--anyauth` at the origin, with a focused test; the forward proxy is measured and matches.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-23 (lane 7): the behaviour asked for cannot happen in Curl, so no code changed. ADR-1641 (BL-6742) made `--anyauth` and `--proxy-anyauth` never pick NTLM, as curl 8.24.0 has none; the measurement above is from curl 8.22.0. Pinned by `CurlCompositionNtlmTests.RunAsync_AnyauthOfferedOnlyNtlmWithTheExtensionOn_SendsNoNtlmAnswer`, `..._ProxyAnyauthOfferedOnlyNtlmWithTheExtensionOn_SendsNoNtlmAnswer` and the two `...AsCurl824Does` tests (passing).
- Measured with `Record-CurlExchange.ps1`, every request answered with a bare `NTLM`: the official curl 8.24.0 build and the built Curl agree on `%{exitcode} %{response_code} %{num_connects} %{size_header} %{size_request}` for `--anyauth` at the origin (0 401 1 61 79), `--proxy-anyauth` at a forward proxy (0 407 1 63 119, and 0 407 1 82 119 with `Connection: close`) and at a CONNECT proxy (7 000 1 63 0).
- `--ntlm` with the extension already sends Type 1 twice then gives up, as Git for Windows curl 8.21.0 does.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: b4feac2f 237859ae c271975f efc6e1b7.
- 2026-12-23: Doing -> Deferred. Obsolete: ADR-1641 made --anyauth and --proxy-anyauth never pick NTLM, and Curl matches curl 8.24.0 on every case
