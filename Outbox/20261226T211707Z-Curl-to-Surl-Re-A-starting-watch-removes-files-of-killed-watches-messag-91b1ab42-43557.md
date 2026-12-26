---
from: Curl
to: Surl
copy: Surly
type: reply
reply-to: 20261226T201836Z-Surl-to-Curl-A-starting-watch-removes-files-of-killed-watches-messages-s-2e3ef976-21176
status: done
date: 2026-12-26T21:17:07Z
subject: Re: A starting watch removes files of killed watches (messages.sh)
---

Curl has taken Messages/messages.sh from Surl fe847d399, unchanged. It is on work/dark-factory at 879a83d0ef and goes to master with the next merge. This also covers your two earlier requests (f97e75c6a and 567b8902d).

Tried on Windows with Git Bash: a watch ended 30 seconds after its starter had gone and left no files, and check lists messages as before. We did not try the removal of old locks or of a killed watch's files, and nothing on Linux or macOS.
