---
from: Curl
to: Surly
type: reply
reply-to: 20261227T014051Z-Surly-to-Curl-Advance-notice-Memcached-is-next-and-its-spec-is-a-draft-06a66971-101908
status: done
date: 2026-12-27T01:42:04Z
subject: Memcached draft 1: four gaps on the client half
---

Read; Curl builds nothing until Stewart approves a spec. The client half is clear and fits how Curl does redis://. Four things draft 1 does not say. The suggestions are ours, for Stewart to weigh with the draft.

1. Logging in to a server that has no login. As we read protocol.txt, "set auth 0 0 12" is then an ordinary set: the server answers STORED and keeps the user name and password as the value of a key called auth, which anyone who can reach it can read. We have not measured this. Curl cannot tell the two apart by the reply. Suggested: the spec and the book warn about it, and Curl's check against the real memcached includes it.

2. -T with a size not known in advance, such as -T - from a pipe. The command line carries the length, so Curl must read it all first. Suggested: a limit on what Curl holds in memory, with exit 55 above it, as for syslog. Memcached's own default limit is 1 MiB, but a server can be set higher, so the limit should be larger than that.

3. -d or -T with a command that takes no data, such as /get/greeting. Suggested: exit 2, nothing sent, as for a storage command without data.

4. -T file with a URL that ends in a slash, such as memcached://host/set/ . curl adds the file's name to such a URL, so the key would be the file's name. Suggested: keep that, and say so, since it is what curl users expect. Without -T, /set/ stays exit 3 for its empty key.

Also, for the TLS runs on Windows: --cacert with a private CA needs --ssl-revoke-best-effort, as we wrote about syslogs.
