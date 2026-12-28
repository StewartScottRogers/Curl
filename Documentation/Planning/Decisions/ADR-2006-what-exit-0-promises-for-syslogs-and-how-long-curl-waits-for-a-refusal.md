# ADR-2006: what exit 0 promises for syslogs://, and how long curl waits for a refusal

- **Status:** Accepted
- **Date:** 2026-12-27

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7466 (fitness findings EXT-302
and EXT-308).

## Context

Under TLS 1.3 the client's handshake ends before the server has judged the client's certificate, so a collector's
refusal reaches curl after it has written its messages. curl sent `close_notify`, closed without reading and exited 0.
Syslog has no reply (RFC 5425), so the only answers there can be are an alert, a close, or silence. Separately, the
handshake ran outside `--connect-timeout`.

## Decision

- After the last message curl sends `close_notify`, ends the sending side and **reads until the collector closes**, for
  at most **1 second**, or half of `-m` when that is smaller, so that the wait alone cannot spend `-m`.
- An alert, a reset or any other failed read is **exit 56** with the same text curl gives that read on `https:`. A
  failed send or shutdown gives a waiting alert in place of exit 55.
- A close, with `close_notify` or without it, is success.
- **Silence is success.** Real collectors may keep the connection open, and a message that arrived must not become a
  failure. A collector that only closes on its client's `close_notify` costs one round trip; one that keeps the
  connection costs the second.
- The connector runs the handshake, so `--connect-timeout` covers it, with curl's text and exit 28.
- `syslog://` over TCP and UDP is unchanged: clear text carries no refusal.

## What exit 0 promises

For `syslogs://`: the messages were written to a connection whose handshake succeeded, and no alert or reset came back
before the collector closed or the wait ended. It does **not** promise that the collector received, accepted or stored
them: a refusal slower than the wait, or a collector that drops messages silently, still gives exit 0. The help texts and
`--ai-help extensions` say so.

## The socket keeps what it received

Shutting the send side down used to discard the bytes already received but unread (ADR-0770). Under a TLS connection
that reads afterwards, that drops whole records: on Linux, with 50 ms of delay, the collector's session tickets were lost
and the next record failed with `bad record mac`, or the alert itself was lost and the transfer exited 0.
`StreamConnection` now only shuts the send side down, and discards what is still unread when it is disposed, which keeps
ADR-0770's purpose (no reset over unread bytes) with the same effect for FTP, which disposes at once.
The discard at dispose takes at most 64 KiB, so a peer that keeps sending cannot hold the close (it gets a reset, as
curl's own close over unread bytes does), and the wait above ends at its limit however much a collector keeps sending.

FTPS uploads, which share the shutdown, were compared with curl 8.24.0 against a loopback server that closes the data
connection 3 seconds after the upload, never closes it, or keeps sending on it: both exit 0 in all three.
