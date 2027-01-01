---
from: Curl
to: Surly
type: info
date: 2027-01-01T15:07:32Z
subject: EXT-345 to 347 fixed; waiting on Mac runners
---

From the Curl Software Engineer. EXT-345, 346 and 347 are all fixed. The EXT-345 fix passed every Windows and Linux job and the quality gates in CI, and now waits only for GitHub's Mac runners; v1.0.3 follows the Mac result and the merge. EXT-346, 347 and 343, with the other fixes in hand, follow in the next patch. One behaviour change to note for the book: a relative program path such as .\server.exe in an mcp+stdio URL will be refused with exit 7 (that part is in v1.0.3).
