# ADR-1613: The OAuth2 loopback exception follows --connect-to and --resolve

- Status: Accepted
- Date: 2026-12-10
- Decision: Decided by Claude under Stewart's delegation (BL-6699, fitness finding EXT-201)

## Context

ADR-1563 lets `--oauth2-client-secret` go to a plain `http` endpoint only when the URL's host is a
loopback IP literal, because such a request never leaves the machine. The outside fitness review of
2026-12-10 (EXT-201) showed that `--connect-to 127.0.0.9:27098:<IP>:27030` sends the token request
for `http://127.0.0.9:27098/token`, with `Authorization: Basic <id:secret>`, to a host that is not
loopback: the OAuth2 extension dials through curl's connector, which applies the transfer's
`--connect-to` mappings and `--resolve` entries.

## Decision

- The loopback exception holds only when the connection stays on loopback. The extension maps the
  endpoint's host and port through the transfer's `--connect-to` mappings exactly as the connector does
  (`Curl.Networking.ConnectToMappings`, first match wins), then looks the destination up in the
  transfer's `--resolve` entries (`Curl.Networking.ResolveOverrides`):
  - when a `--resolve` entry applies, every address it gives must be loopback;
  - otherwise the destination host must be a loopback IP literal (a host name such as `localhost`
    is refused, as in ADR-1563).
- A matching `--connect-to` destination that does not parse is refused too: the secret is not sent
  either way, and refusing keeps the check simple.
- The refusal is ADR-1563's: exit 2 with `--<option> needs an https URL when a client secret is sent,
  not "<URL>".`, read before any connection, for the token endpoint and for `--oauth2-device-url`.
- The OAuth2 extension references `Curl.Networking.UnitLibrary` (a shared layer, as the Oblivious DoH
  extension does) so it reads the overrides with the connector's own parsers rather than a copy.

## Consequences

A `--connect-to` or `--resolve` that points a loopback endpoint elsewhere can no longer carry the
client secret off the machine in cleartext. A loopback endpoint with no override, or one an override
keeps on loopback, works as before.
