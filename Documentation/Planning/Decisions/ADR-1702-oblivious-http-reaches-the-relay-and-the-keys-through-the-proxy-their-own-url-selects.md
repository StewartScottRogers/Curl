# ADR-1702: Oblivious HTTP reaches the relay and the keys through the proxy their own URL selects

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation (fitness finding EXT-238, BL-6992). Extends ADR-1157 and ADR-1691. Amended by ADR-1748, which removes the default gateway GET.

## Context

`--ohttp-relay` sends the encapsulated request, and `--ohttp-keys` fetches the key configuration, by handing curl's own
handler the transfer with another URL. The proxy came along with it, although curl had chosen it for the hidden target. So
`http_proxy` did not apply to an `http` relay in front of an `https` target, `NO_PROXY` naming the relay did not exempt it,
and `https_proxy` carried a request to an `http` relay.

## Decision

- **Each request chooses by its own URL**: the relay POST by the relay's, a `--ohttp-keys` URL by its own, and the default
  `/.well-known/ohttp-gateway` GET by the target's, which serves it. The hook asks the host's `EndpointProxySelector`
  (ADR-1691), so `-x`, `-U`, `--noproxy` and the proxy variables mean what they mean for every other extension request.
- **The route is replaced in the transfer** with `TransferContextRequests.RoutedThrough`, so curl's handler still makes the
  connection, with its proxy authentication, `--preproxy` and proxy trust.
- **It fails closed.** A proxy text that cannot be used ends the transfer with curl's own result before anything is sent to
  that server. A proxy that does not answer ends it with that failure and no other attempt.
- **The target's `--alt-svc` alternative is not followed** for these requests: it belongs to the target's origin.

## Consequences

- A relay the user reached directly because only the target was in `NO_PROXY` is now reached through the proxy, and must be
  named there itself to stay direct.
- The HTTP version the transfer asks for, including one that an alternative service set, still applies to these requests.
- A host that lends the hook no services keeps the transfer's proxy. The console and `Curl.Api` both lend them.
