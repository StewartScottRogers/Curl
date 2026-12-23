# ADR-1829: FTP active mode is refused under a tunnel

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7240)

## Context

With `-P`, FTP has the server connect back to a port on this machine. Under `--ssh-jump` curl sent `EPRT` with the address of a
listener here (measured). The server is behind the jump host: it either cannot reach that address, or reaches it outside the
tunnel, with the file in the clear. SSH has remote forwarding (RFC 4254 section 7.1) and the WireGuard stack could accept
connections, but neither is built, and jump hosts commonly forbid the first.

## Decision

- Under a hook that opens a tunnel (`IConnectionHook.OpensTunnel`, ADR-1828) `-P` fails with exit 30, `CURLE_FTP_PORT_FAILED`, and
  `--ssh-jump cannot be used with --ftp-port (-P): the server would have to connect back outside the tunnel`.
- The listener carries the refusal (`IConnectionListener.RefusalBeforeListening`), and the FTP handler reads it before it looks up
  `-P`'s address, binds a port or sends `EPRT` or `PORT`. The FTP library knows of no extension.
- It is refused when the data connection is needed, after login, as curl's own `-P` failures are, and not while options are parsed:
  `-P` with any other scheme does nothing, in curl too, and stays harmless.
- OAuth 2.0's loopback redirect listener is not affected: a browser on this machine connects to it.

## Consequences

- Passive mode, the default, works through both tunnels (ADR-1815).
- `--npipe` and `--vm-socket` keep curl's listener: they are not tunnels.
