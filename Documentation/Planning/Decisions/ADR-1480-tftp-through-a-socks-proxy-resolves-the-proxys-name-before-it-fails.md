# ADR-1480: `tftp://` through a SOCKS proxy resolves the proxy's name before it fails

- Status: Accepted. Decided by Claude under Stewart's delegation.
- Date: 2026-11-28
- Task: BL-6103
- Amends: ADR-0096 (the SOCKS part).

## Context

ADR-0096 has `tftp://` through a SOCKS proxy send nothing and exit 97
`Send failure: Socket is not connected`. That was measured with a proxy that resolves.

Measured on Windows with curl 8.22.0 (Schannel), `curl -sS -x <proxy> tftp://127.0.0.1:1/x`:

- `socks4`, `socks4a`, `socks5` and `socks5h` to `nonexistent.invalid:1`, with or
  without a file name in the URL: exit 5 `Could not resolve proxy: nonexistent.invalid`.
- The same with a control code in `-u`: exit 43, the credential refusal.
- A proxy that resolves: exit 97, `%{remote_ip}` empty.

## Decision

`TftpProtocolHandler` opens a datagram channel to the SOCKS proxy's host and port and
closes it without sending anything. An open that fails with exit 6 becomes exit 5, its
`Could not resolve host:` reworded `Could not resolve proxy:` and cut to curl's 255
characters; any other failed open is returned unchanged; a successful one ends in exit 97
as before.

The engine gives the handler the numbered datagram connector without the end-point
recorder for this open, so the proxy's channel is not reported as the transfer's
connection.

## Why

- It is what curl prints.
- Opening a UDP channel resolves the name through `--resolve`, the DNS cache and the
  chosen resolver, and sends nothing, so no new member is needed on `IDatagramConnector`.
