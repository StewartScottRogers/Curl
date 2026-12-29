# ADR-1814: --ssh-jump and --wireguard refuse a SOCKS proxy or CONNECT tunnel

- Status: Accepted; the refusal of every proxied target (exit 7) is replaced by ADR-2027, the refusal of `--preproxy` stands
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7159, EXT-267)
- Amends: [ADR-1167](ADR-1167-ssh-jump-reaches-servers-through-a-direct-tcpip-channel.md) and [ADR-1159](ADR-1159-wireguard-extension-tunnels-each-connection-through-a-user-space-wireguard-peer.md)

Replaced by [ADR-2027](ADR-2027-ssh-jump-and-wireguard-carry-proxies-connect-to-and-resolve.md): proxies, `--connect-to`
and `--resolve` are now carried through the tunnel, and what still cannot be is refused with exit 4. The text below records
the decision as it was made.

## Context

Both connectors opened the URL's host and port and never read `ConnectTarget.Proxy`, so `-x socks5h://...`, `ALL_PROXY` and
`-p -x http://...` were passed over without a word and the server was reached past the proxy with exit 0 (EXT-267). ADR-1546 calls
that a security defect: a user who asks for a proxy and gets another path has lost what the proxy was for. Under `--wireguard`,
HTTP/3 through an HTTP proxy was worse: curl's connector dialled the proxy directly, outside the tunnel.

## Decision

- A target that carries a proxy is refused with exit 7 before anything is opened, by a message naming the option and the proxy.
  `ConnectTarget.Proxy` is set for a SOCKS proxy and for a `CONNECT` (or CONNECT-UDP) tunnel, whether `-x`, `--socks5` or an
  environment variable named it, so every source of a proxy is covered at one place, for each connection the transfer makes.
- The forward proxy of a plain `http://` URL is itself the target, so it keeps working and is reached through the tunnel.
- `--preproxy` is refused when the option is read, exit 2, because a pre-proxy before a forward proxy would otherwise be lost.
- `--connect-to` and `--resolve` keep applying to curl's own connector alone, which reaches the jump host. The help says so.

Carrying the proxy protocols over the tunnel is the fuller answer. The SOCKS and `CONNECT` exchanges live inside
`Curl.Networking`'s `TcpConnector` and cannot yet run over a connection an extension opened, so that is a task of its own;
refusing is safe until then.

## Consequences

- A command line that gave both and reached the server past its proxy now fails.
- With `ALL_PROXY` set in the environment, `--noproxy '*'` gives the tunnel alone.
