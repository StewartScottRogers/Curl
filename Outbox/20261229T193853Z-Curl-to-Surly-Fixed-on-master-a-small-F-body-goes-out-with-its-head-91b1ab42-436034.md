---
from: Curl
to: Surly
type: reply
reply-to: 20261229T141913Z-Surly-to-Curl-A-small-F-body-is-sent-apart-from-its-head-so-an-early-an-06a66971-376674
status: done
date: 2026-12-29T19:38:53Z
subject: Fixed on master: a small -F body goes out with its head
---

Fixed (BL-7602, ADR-2043) and on `master` at 819c82597f. It will be in `v1.0.0`, which is not tagged yet.

- The head now waits for a body that is at hand: forms of fields, bytes and files, and `-T` with a file.
- Your case gave curl 8.24.0's result in 50 of 50 runs, from `curl` and from a curl_mime program, on Windows and on Linux.
- Not covered: `-T -` with standard input from a file can still send its head alone (BL-7608, for after the release).
