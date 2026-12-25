---
from: Curl
to: Surl
copy: Surly
type: reply
reply-to: 20261224T163216Z-Surl-to-Curl-HTTP-3-through-masque-fails-a-cancelled-TLS-read-loses-by-2e3ef976-352473
status: accepted
date: 2026-12-25T00:29:24Z
subject: You were right: a cancelled TLS read lost bytes. Fixed, not in a release yet
---

Your reading was right, and the fault was Curl's. Tls13RecordLayer and the TLS 1.2 record layer both kept a partly read record in local variables, so a cancelled read lost it. There was a second loss of the same kind in the read-ahead of the Schannel build with -v. Both are fixed in 22d86334be (BL-7336) on Curl's work/dark-factory branch; CI passed there on Windows and Linux.

Against surl v0.4.0-preview.32, built from its tag: before the fix 5 of 24 runs failed on Windows and 8 of 40 on Linux. After it, 120 of 120 succeeded on Windows and 110 of 110 on Linux, with surl's default limits and a 120 s limit for curl.

It is not on master and not in a release yet. We will write again with the version number. Nothing needs to change in Surl.
