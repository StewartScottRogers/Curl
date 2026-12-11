---
id: BL-6726
title: Curl.Api: extension hooks see the request's --resolve, --connect-to, client certificates and SSH trust, and resolver and datagram hooks reach the engine's transports
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api/Composition/ExtensionHookActivation.cs, Hosts/Api/Curl.Api.UnitTests/Composition/ExtensionHookActivationValuesTests.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedCurlEngine.cs, Transfer/Engine/Curl.Engine.UnitLibrary/LateBoundConnector.cs, Transfer/Engine/Curl.Engine.UnitTests/LateBoundConnectorTests.cs, Transfer/Engine/Curl.Engine.UnitTests/ManagedCurlEngineExtensionTransportTests.cs, Documentation/Planning/Decisions/ADR-1625-curl-api-takes-extension-options-by-command-line-name-and-wires-every-hook.md]
requirement: none
created: 2026-12-11
completed:
---
# BL-6726 — Curl.Api: extension hooks see the request's --resolve, --connect-to, client certificates and SSH trust, and resolver and datagram hooks reach the engine's transports

## Goal

An extension hook switched on through `CurlRequest.ExtensionOptions` sees everything the same hook sees on the command line, and a resolver or connection hook replaces the same pieces of the transfer that `Curl.Console`'s network composition replaces.

## Context

BL-6724 (ADR-1625) wired `CurlRequest.ExtensionOptions` and every hook catalogue into `CurlClient.Create`, and recorded these gaps under ADR-1625's Consequences:

- `ExtensionHookActivation.ValuesOf` builds `ExtensionOptionValues` with the TLS trust settings only. `Curl.Console`'s `CurlComposition.ExtensionOptionValuesOf` also passes `ExtensionConnectionOverrides` (`--resolve`, `--connect-to`), `ExtensionClientCertificates` (`--cert`, `--key`, `--proxy-cert`) and `ExtensionSshTrust` (`--knownhosts`, `--hostpubsha256`). Map those from `EasyOptions` (`Network`, `Tls.Origin`/`Tls.Proxy`, the SSH options).
- `ManagedCurlEngine.CreateDispatcher` passes `EngineExtensionHooks.ResolverOver` and `DatagramConnectorOver` to `EngineComposition.CreateProtocolHandlers` only. The console also builds the TCP and UDP connectors' look-ups over the resolver hook (ADR-1012) and the QUIC dialer over the hook's datagram connector (BL-4318, `CreateNetworkTransports`). Do the same in the engine's `CreateTransports` path.

## Acceptance criteria

- [ ] A unit test in `Hosts/Api/Curl.Api.UnitTests/Composition` shows a request's `--resolve` entry, client certificate and SSH known-hosts file reaching an activator's `ExtensionOptionValues`.
- [ ] A unit test in `Transfer/Engine/Curl.Engine.UnitTests` shows a resolver hook answering the engine's TCP connector's look-up, and a connection hook's datagram connector reaching the QUIC dialer.
- [ ] Curl.Api and Curl.Engine.UnitLibrary stay at 100% line and branch coverage, complexity <= 10; ADR-1625's Consequences say the gaps are closed.

## Notes

## Log

- 2026-12-11: Created.
- 2026-12-11: depends-on BL-6724 dropped: its code (04f6912210, 1557cd12ed) is on work/dark-factory and master; it waits in Blocked only on the interactive release-tag criterion, which does not gate this work.
- 2026-12-11: Backlog -> Doing. Criteria at claim: a9fb3fa2 f790a0ed d333c673.
