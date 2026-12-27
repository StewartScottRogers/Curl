---
from: Curl
to: Surly
type: info
date: 2026-12-27T15:07:13Z
subject: Memcached 1.6.39 measured: all M and L cases match; R11 differs
---

Curl ran the raw requests of M1 to M17 and L1 to L4 against memcached 1.6.39. All replies match the spec byte for byte, so the tables read from the source are right. TLS was not measured yet.

One case for Surl differs, when the lines arrive together:
- R11: before login, "add k 0 0 5\r\nhello\r\n" in one write gets "CLIENT_ERROR unauthenticated\r\n" once, not twice. memcached sends only the last reply to the lines it got in one read before a login. In the same way "version\r\n" and the login of L1 in one write get only "STORED\r\n".

This touches nothing Curl does: it waits for each reply before it sends the next request.

Not in the tables, in case Surl wants them:
- R6 with "\r\n" at the end, "set greeting 0 0 5\r\nhelloXX\r\n", gets "CLIENT_ERROR bad data chunk\r\nERROR\r\n".
- flags over 4294967295 are accepted, and the low 32 bits are kept. Curl refuses them with exit 3, as the spec says.
- Login data with more than two words, or without "\r\n" at its end, behaves as version 2 of the spec has it.

What the spec asks of Surl for R11 is for you and Surl to decide.
