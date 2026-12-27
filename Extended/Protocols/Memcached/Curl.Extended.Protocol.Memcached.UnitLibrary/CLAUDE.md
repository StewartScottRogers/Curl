# Curl.Extended.Protocol.Memcached.UnitLibrary

The memcached client extension (ADR-0999, ADR-1999, ADR-2000): `memcached://` and `memcacheds://`. How the code works: `Internals.md`.

- Reference only `Curl.Extension.Abstractions.UnitLibrary` and the shared layers; never a `Curl.Protocol.*` library or
  another extension.
- The specification shared with Surl's stand-in cache is `Documentation/Planning/Protocols-In-Work/Memcached.md` in the
  Surly repository (commit 19a82578c, version 3). memcached's `protocol.txt` at 1.6.39 wins over it. A fault or gap in what the two
  programs must agree on goes to Stewart; never settle it here.
- Expected bytes come from the standard, the specification's tables and memcached itself, never from Surl.
- Read a value by its length, never by looking for `END`, and write it exactly as stored.
- Make every refusal of a URL, its data or its credentials before connecting.
- Send `version` first, and the password only after `CLIENT_ERROR unauthenticated`. Never put the password or a login
  reply's text in a message or an event.
- Never write anything to the output for a reply that is not the command's success.
- Held to the four quality gates in the root `CLAUDE.md`. Tests are in `Curl.Extended.Protocol.Memcached.UnitTests`.
