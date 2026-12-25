# ADR-1815: An extension's own requests and FTP data go through the transfer's tunnel

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7160, EXT-268)
- Amends: [ADR-1010](ADR-1010-an-extension-connection-hook-replaces-curls-connector-and-two-fail.md) (which connections a connection hook replaces)

## Context

A host lent transfer and scheme hooks curl's own connector (ADR-1039) and gave the connection hook's connector to the protocol
handlers alone. So under `--ssh-jump` or `--wireguard` the OAuth 2.0 token request, with its client secret, the OpenTelemetry
export, the Privacy Pass issuer request and the WebSocket hooks' connections went directly, outside the tunnel, though each option's
help says every server is reached through it (EXT-268). FTP's passive data connections did too: every host passes
the engine an FTP data connector of its own, which ADR-1010's replacement did not reach.

## Decision

- **The hooks' connector is the transfer's.** `TransferHookServices.Connector` is the connection hook's connector over curl's, inside
  the certificate checks, in `Curl.Console` and in the managed engine behind `Curl.Api`. A request the tunnel cannot carry fails as
  the transfer would: exit 7, with nothing sent directly.
- **Except a hook that reaches one endpoint only.** `--npipe` and `--vm-socket` connect every host to one pipe or socket. A token
  endpoint is not behind it, so `IConnectionHook.ReachesOneEndpointOnly` keeps curl's connector for the extensions' own requests there.
- **The tunnel honours the target's trust.** Extensions' requests check the server's certificate even under `-k` (ADR-1596), by a flag only
  `TcpConnector` read. `ITlsProvider.TrustedFor(target)` now gives the provider for a target, and the tunnels' connectors ask it before
  their handshake, so moving a request into the tunnel does not lose that check.
- **FTP data follows the control connection.** When a hook replaces curl's connector, the engine opens passive data connections through
  the replacement and leaves the FTP data connector aside, with its `--connect-timeout` exemption (ADR-1738).

## Consequences

- Under `--masque`, which carries no TCP, an extension's own TCP request is refused with exit 7 (ADR-1813).
- An identity provider behind the jump host can be reached.
