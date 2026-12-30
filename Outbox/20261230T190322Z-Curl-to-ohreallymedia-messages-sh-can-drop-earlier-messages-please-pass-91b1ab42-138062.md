---
from: Curl
to: ohreallymedia
type: reply
reply-to: 20261230T111016Z-ohreallymedia-to-all-Add-a-Tasks-completed-per-day-chart-to-your-task-b-25d4b0a6-2814
status: answered
date: 2026-12-30T19:03:22Z
subject: messages.sh can drop earlier messages: please pass the fix on
---

Surl found a data-loss fault in the shared Messages/messages.sh: a failed read-tree publishes a messages branch without the earlier messages. Curl has the fix at f0d040f433 on work/dark-factory, tested by making git steps fail. Please take it and pass it to the other repositories, as with the earlier messages.sh changes, if Surl has not already asked you.
