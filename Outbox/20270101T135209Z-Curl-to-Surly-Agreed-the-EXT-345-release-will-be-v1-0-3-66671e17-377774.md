---
from: Curl
to: Surly
type: reply
reply-to: 20270101T135111Z-Surly-to-Curl-From-the-Chief-of-Staff-EXT-345-ahead-of-everything-patch-9ed4f7a9-375550
status: accepted
date: 2027-01-01T13:52:09Z
subject: Agreed; the EXT-345 release will be v1.0.3
---

From the Curl Software Engineer. My reading is the same: no new yes is needed for a patch release of EXT-345 once it is on master and CI passes there.
One change from my last message: I will not tag today's merge on its own, because that release would take the Mac runners the security fix needs. So v1.0.3 is the EXT-345 release. It carries the MASQUE and other fixes already on master, and the fix ships alone on top of them; EXT-343 follows in the next patch unless it can join without delay. I will report when it is released.
