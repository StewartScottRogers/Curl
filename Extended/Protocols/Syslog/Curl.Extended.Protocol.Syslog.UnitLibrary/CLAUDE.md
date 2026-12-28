# Curl.Extended.Protocol.Syslog.UnitLibrary

The syslog client extension (ADR-0999, ADR-1971, ADR-1972, ADR-2006): `syslog://` and `syslogs://`. How the code works: `Internals.md`.

- Reference only `Curl.Extension.Abstractions.UnitLibrary` and the shared layers; never a `Curl.Protocol.*` library or
  another extension.
- The specification shared with Surl's collector is `Documentation/Planning/Protocols-In-Work/Syslog.md` in the Surly
  repository (commit 7047e15b). RFC 5424, 5426, 6587 and 5425 win over it. A fault or gap in what the two programs must
  agree on goes to Stewart; never settle it here.
- Expected bytes come from the standards and the specification's tables, never from Surl.
- Never put a byte order mark before MSG, and never change the bytes of the text.
- Get the time from the injected `TimeProvider` and the computer's host name from the injected function.
- Never hold a whole upload in memory, and never bypass the transfer's proxy.
- Make every refusal before a connection is opened.
- Held to the four quality gates in the root `CLAUDE.md`. Tests are in `Curl.Extended.Protocol.Syslog.UnitTests`.
