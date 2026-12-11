# ADR-1612 — An xmpp message to another server's user waits three seconds for that server's bounce before the stream closes

- Status: Accepted
- Date: 2026-12-10
- Task: BL-6708
- Decided by Claude under Stewart's delegation.

## Context

EXT-211: `xmpp://localhost/x@unreachable.invalid -d hi` exited 0. The client sent the message, then at once `</stream:stream>`. The server accepted the stanza, tried to open a server-to-server connection, failed, and sent a `<message type='error'>` with `remote-server-not-found` (RFC 6120, 8.3.3.8) only after the client had closed. A message the server refuses while the stream is open already fails (`service-unavailable`, `jid-malformed`), so a lost remote message was the odd one out.

## Decision

- When the request is a message whose recipient's domain differs from the domain logged in to (case-insensitive; the resource is ignored), the client reads the stream for `XmppClientFlow.BounceWindow` (3 seconds, waited on the transfer's `TimeProvider`) before sending `</stream:stream>`. An error stanza in the window fails the transfer with exit 8 and `XMPP stanza error: remote-server-not-found`; a stream error likewise; other stanzas are ignored.
- The wait ends early when the server closes the stream. The read still outstanding when the window ends is kept and awaited by the close-and-drain step, so no byte is read twice.
- A message to the logged-in domain, and a disco query, do not wait: the server answers a local refusal in the stream already.
- Three seconds covers the observed DNS failure round trip (about 0.4 s) with room; XMPP has no acknowledgement for a message, so a slower server failure, or a delivered message, still exits 0. The cost is three seconds on each successful remote message.

## Consequences

Remote delivery is still not confirmed (XEP-0184 receipts need the recipient's support), but the common refusal, an unresolvable or unreachable domain, now fails.
