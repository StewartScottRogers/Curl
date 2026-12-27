# ADR-1972: how curl sends syslog messages over UDP and TCP

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7397. The first two points below
were decided by the coordinating session, and the book (Surly) was told of them.

## Context

The syslog specification shared with Surl names `-u` as refused and does not say what a user name in the URL, or a `-T`
file with no line that has text, does. curl adds a `-T` file's name to a URL whose path ends in `/` and has no query,
which would give a correct syslog URL a path the specification refuses. The specification says nothing of proxies.

## Decision

- A user name or password in the URL is refused with exit 4, as `-u` is, and so is one `-n` reads from a netrc file.
- A `-T` file with no line that has text opens no connection, sends nothing and gives exit 0.
- `-T` adds no file name to a `syslog:` or `syslogs:` URL: neither names a resource. `UploadUrl` in `Curl.Cli` makes
  the exception by scheme, as `UploadTransferUrl` already names the cloud storage schemes; the handler never sees the
  URL as typed, so it could not take the name back out.
- A UDP datagram goes to the host's first address on a socket that is not connected. A connected socket would report a
  closed port at the second message and not at the first, so whether `-T` failed would depend on timing; syslog promises
  no delivery (RFC 5426 section 5). A name whose first address has no collector loses its messages.
- A proxy is never bypassed. TCP tunnels through it, and UDP goes through an HTTP proxy's CONNECT-UDP or a SOCKS5
  relay. A SOCKS4 proxy carries no datagram, so UDP through one is exit 97; it is not turned into TCP, which would be
  another carrier than the one asked for, with another framing.
- An unknown `--syslog-transport` value is exit 2, and `--ssl-reqd` with `syslog://` is exit 64 with either transport.
