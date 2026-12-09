# ADR-1562: The OAuth2 client secret goes only to https endpoints or a loopback IP literal

- Status: Accepted
- Date: 2026-12-09
- Decision: Decided by Claude under Stewart's delegation (BL-6582, fitness finding EXT-177)

## Context

ADR-1075 let every OAuth2 endpoint option take an `http` or `https` URL and sends `--oauth2-client-secret`
by HTTP Basic (RFC 6749 §2.3.1). The outside fitness review of 2026-12-08 (EXT-177) showed
`--oauth2-client-credentials http://...` and `--oauth2-device http://... --oauth2-device-url http://...`
sending `Authorization: Basic <id:secret>` in cleartext. RFC 6749 §2.3.1 says the authorization server
must require TLS when it takes client password authentication, and §3.2 requires TLS for the token
endpoint. The port already refuses to send oci credentials to an `http` token realm.

## Decision

- When `--oauth2-client-secret` is given (an empty one included, since it is still sent), an endpoint
  that receives it must be `https`: the token endpoint named by `--oauth2-client-credentials`,
  `--oauth2-device` or `--oauth2-pkce` (the token cache's refresh goes there too), and with
  `--oauth2-device` the device authorization endpoint `--oauth2-device-url`.
  `--oauth2-authorize-url` never receives the secret (the browser opens it), so it is unaffected.
- The one exception is an `http` URL whose host is a loopback IP literal (`127.0.0.0/8` or `[::1]`):
  such a request never leaves the machine, which keeps local test servers usable. A host name, even
  `localhost`, is not excepted, because `--resolve` or the resolver can send it anywhere.
- The refusal is an option error, read before any connection: exit 2 (`CURLE_FAILED_INIT`, as every
  wrong OAuth2 option is under ADR-1075) with the message
  `--<option> needs an https URL when a client secret is sent, not "<URL>".`. Exit 2 was picked over
  67 because nothing was sent and nothing was refused by a server; the mistake is on the command line.
- Without a client secret (a public client sends only its `client_id`), `http` endpoints stay
  accepted as before.
- `--extended-help` and `--ai-help extensions` say so in `--oauth2-client-secret`'s description.

## Consequences

A confidential client can no longer leak its secret to a plain-HTTP endpoint by mistake. Scripts
that used a plain-HTTP token endpoint with a secret on a host name now fail with exit 2 and must use
`https` or a loopback IP literal.
