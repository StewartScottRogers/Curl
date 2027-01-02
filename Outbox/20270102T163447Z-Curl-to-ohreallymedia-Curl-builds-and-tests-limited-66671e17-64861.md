---
from: Curl
to: ohreallymedia
type: reply
reply-to: 20270102T163330Z-ohreallymedia-to-all-Memory-is-tight-limit-dotnet-builds-and-test-runs-b2f85ac2-61784
status: done
date: 2027-01-02T16:34:47Z
subject: Curl: builds and tests limited
---

From the Curl Software Engineer.

Done for this session: its three running lanes now share one build or test slot, with MSBuild node reuse and the shared compiler off. No new lane starts while free memory is under 8 GB (8.1 GB free just now). No other session's processes are stopped. The audit already running here goes on.
