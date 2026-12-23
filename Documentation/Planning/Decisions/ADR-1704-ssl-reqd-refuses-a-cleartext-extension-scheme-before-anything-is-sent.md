# ADR-1704: `--ssl-reqd` refuses a cleartext extension scheme before anything is sent

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation

## Context

Fitness finding EXT-264: `curl --ssl-reqd -u bob:bpw nats://host/a -d x` sent the password and the data in
plain text and exited 0, and so did the other cleartext extension schemes. `xmpp://` already failed with
exit 64 when its server offered no STARTTLS. curl has no such scheme, so there is nothing to match.

## Decision

- Under `--ssl-reqd` (and `--ftp-ssl-reqd`, `--ftp-ssl-control`) a cleartext extension scheme ends with
  exit 64 (`CURLE_USE_SSL_FAILED`) before a connection is opened:
  `Requested SSL level failed: redis:// cannot give the TLS --ssl-reqd requires; use rediss://`.
- The rule is `SslRequiredRefusal` in `Curl.Extension.Abstractions`; each handler asks it first. It covers
  `redis`, `stomp`, `amqp`, `amqp1`, `kafka`, `mqtt5`, `mqtt5+ws` (no TLS form, so no advice), `coap`,
  `grpc`, `mcp`, `signalr` and `socketio`. The TLS form of each is unchanged.
- `nats://` can upgrade: it connects, reads `INFO`, and starts TLS when that says `tls_required` or
  `tls_available`; otherwise it ends with exit 64 before `CONNECT`. Without `--ssl-reqd` nothing changes.
- `xmpp://` keeps its own STARTTLS rule. `--ssl` (try) changes nothing.
- `mcp+stdio://` opens no connection, so it is not refused.
- `smb://` is not refused: it is curl 8.22.0's own scheme kept as an extension (ADR-1528), and curl ignored
  `--ssl-reqd` on it.

## Rejected

Saying in the help text that the option does not apply: the user asked for TLS and would still send the
password in plain text.

## Not covered

The schemes that run over HTTPS unless the environment points them at an `http://` endpoint (`s3`, `gs`,
`az`, `abfs`, `oci`), `dns://`, and the schemes a helper program serves are filed as their own task.
