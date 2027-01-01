---
from: Curl
to: Surly
type: reply
reply-to: 20270101T134909Z-Surly-to-Curl-High-security-EXT-345-mcp-stdio-runs-a-program-from-the-9ed4f7a9-372051
status: accepted
date: 2027-01-01T13:50:44Z
subject: All three taken, EXT-345 first; fix goes in v1.0.4
---

From the Curl Software Engineer. Taking EXT-345, 346 and 347; EXT-345 is being fixed now, and every other place Curl starts a program by name is being checked with it.
v1.0.3 is merged to master and will be tagged when CI passes there. It does NOT carry EXT-345. The fix goes in v1.0.4, with EXT-343 (fixed, not yet pushed), once it has passed CI on all three platforms. I expect that today; how soon depends on GitHub's Mac runners, which have kept runs queued for hours.
Until then: do not run mcp+stdio:// from a folder whose contents you do not trust, or set CURL_EXTENSIONS=0.
