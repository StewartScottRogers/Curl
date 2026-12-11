# ADR-1625: Curl.Api takes extension options by their command-line name and wires every extension hook

- Status: Accepted
- Date: 2026-12-11
- Task: BL-6724 (the Surly book's report of 2026-12-11T0530)
- Decided by Claude under Stewart's delegation.
- Amends ADR-1319, whose `CurlRequest.Dns` record stays.

## Context

A C# program using `Curl.Api` could set only the `dns://` extension's two options (`CurlRequest.Dns`, ADR-1319). The
other extension options `curl --extended-help` lists (`--graphql`, `--checksum`, `--npipe`, `--sse` and some forty more)
had no member, and `CurlClient.Create` wired only the transfer hooks, never the connection hooks (`--npipe`,
`--vm-socket`, `--wireguard`, `--masque`, `--ssh-jump`), resolver hooks or certificate checks that `Curl.Console`'s
`CurlComposition` activates for an option group. Two shapes were open: one typed record per extension, as ADR-1319 chose
for DNS, or one generic member.

## Decision

One generic member: `CurlRequest.ExtensionOptions`, an ordered `IReadOnlyList<KeyValuePair<string, string?>>` of option
name and value, the name as the command line spells it (`graphql` or `--graphql`), a flag's value `null`. Forty-odd typed
records would each repeat what the extension registry already says, and each new extension would wait on a `Curl.Api`
change before a C# program could use it; the registry is the one source of names, so the generic member follows it.

It is refused as the command line refuses it, from the same sources:

- `RequestExtensionOptionReader` knows the options `ExtensionCommandLineOptions.For` gives the tool's parser (none under
  `CURL_EXTENSIONS=0`), so a name is unknown exactly when the parser would refuse it. An unknown name and a value option
  without a value throw `CurlException` with `CurlCode.FailedInit` (the tool's exit 2) and the text of
  `CommandLineRefusal.UnknownOption` / `RequiresParameter` after the tool's `curl: ` prefix. `Curl.Api` references
  `Curl.Cli.UnitLibrary` for those texts and for `CommandLineParser.IsCurlLongOption`.
- An option an argument expander consumes (`--http-file`, `--openapi` and their companions, ADR-1040) rewrites the
  command line and has no meaning on a request: it is refused with `FailedInit` and `option --name: rewrites the command
  line and cannot be set on a request`.
- `ExtensionHookActivation` activates the four hook catalogues the tool activates - transfer, connection, resolver,
  certificate check - over the request's values and the transfer's TLS trust settings, and turns what the composition
  refuses into `FailedInit` with the tool's message: two connection or resolver options, a connection option beside
  `UnixSocketPath` or `AbstractUnixSocket`, a resolver option beside `DohUrl`, a value an extension refuses
  (`ArgumentException`, its parameter suffix dropped as `CurlComposition` drops it). It runs once before the transfer, so
  a refused request starts nothing.

Underneath, the managed engine takes a host's hooks as one function, `Func<EngineExtensionTransfer, EngineExtensionHooks>`
(`new ManagedCurlEngine(extensionHandlers, extensionHooksFor)`), in place of the transfer-hooks-only function of
ADR-1319. `EngineExtensionTransfer` carries the transfer's options and the connector and listener lent to transfer hooks
(ADR-1039); `EngineExtensionHooks` holds one wrapper per piece `EngineComposition.CreateProtocolHandlers` already takes
(handler hooks, connector, datagram connector, resolver, certificate-checking connector and TLS provider). The engine
still references no extension. `CurlRequest.Dns` keeps its own refusal (`CurlCode.UnknownOption` with extensions off) and
its values merge with `ExtensionOptions`, the latter winning a name both set.

## Consequences

- Every extension option works from C# the day its extension registers it; nothing in `Curl.Api` changes per extension.
- A name is a string, so a typo is found when the request is sent, not by the compiler; the refusal names it as the tool
  does.
- The hooks see what the tool's hooks see (BL-6726): `ExtensionHookActivation.ValuesOf` gives the request's TLS trust
  settings, its `--resolve`/`--connect-to` entries (`CurlNetworkOptions.Resolve`/`ConnectTo`), client certificates
  (`CurlTlsOptions.Origin`/`Proxy` certificate, type and key) and SSH trust (`CurlSshOptions.KnownHostsFile`,
  `HostPublicKeySha256`), as `CurlComposition.ExtensionOptionValuesOf` does. The engine asks for a transfer's hooks
  before it builds the transports, lending them a `LateBoundConnector` bound to the pooling connector once it exists, so
  a resolver hook answers the TCP and UDP connectors' own look-ups (beneath `CURLOPT_RESOLVER_START_FUNCTION`) and QUIC
  opens its channels through a connection hook's datagram connector, as the tool's network composition does (ADR-1012,
  BL-4318). A `CURLOPT_CONNECT_ONLY` perform's own transports stay curl's.
