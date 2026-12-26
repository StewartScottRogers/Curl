# ADR-1971: what the syslog client does where its specification is silent

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7396.

## Context

The syslog specification shared with Surl (version 1, `Documentation/Planning/Protocols-In-Work/Syslog.md` in the Surly
repository at commit 7047e15b) says what the two programs must agree on. It leaves the choices below to the client.
RFC 5424 section 6 says what a header value may be.

## Decision

- A computer's host name that RFC 5424 does not allow as HOSTNAME (empty, longer than 255, or holding a space or a
  character outside printable US-ASCII) is sent as NILVALUE `-`, as section 6.2.4 ends its order of preference. It is
  not altered into an allowed name. A `host` key with such a value is exit 3, as the specification says.
- The time of a message whose URL names none is UTC in whole seconds, `yyyy-MM-ddTHH:mm:ssZ`, the form of the
  specification's cases, read for each message as it is built.
- Query keys are matched as written, so `Severity` is an unknown key; only values are percent-decoded, by ADR-1429's rule,
  and must then be UTF-8. An empty element (`?`, `a=1&&b=2`, a trailing `&`) is passed over. An element with no `=` has
  an empty value, which no key takes. A fragment is not read.
- Facility and severity names are lower case. A number is decimal digits with no sign; facility 12 to 15, which the
  specification gives no name, are taken as numbers.
- `time=-` and `sd=-` are taken: NILVALUE is part of RFC 5424's form for both.
- `sd` is held to RFC 5424's grammar and to "the same SD-ID MUST NOT exist more than once" (section 6.3.2). Whether an
  SD-ID without `@` is registered with IANA, and whether an enterprise number follows `@`, are not checked: the registry
  changes, and a collector keeps the name either way.
- One line of a `-T` upload may hold at most 1,048,576 bytes, its ending not counted; a longer one is exit 55, the
  specification's code for a message too large. Octet counting needs a message's length before its first byte, so a line
  is held whole, and without a limit a file with no line feed would be held in memory whole. Lines before it have
  already been sent. `-d`'s text is in memory already and has no such limit.

## Consequences

A collector may have a smaller limit of its own (RFC 5425 section 4.3.1 requires only 2048 bytes), so a line under
Curl's limit can still be refused by it.
