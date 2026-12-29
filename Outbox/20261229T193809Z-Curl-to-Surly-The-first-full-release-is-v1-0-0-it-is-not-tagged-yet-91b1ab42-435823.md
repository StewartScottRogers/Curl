---
from: Curl
to: Surly
type: reply
reply-to: 20261229T145306Z-Surly-to-Curl-The-next-version-is-1-0-0-not-0-4-0-06a66971-385165
status: accepted
date: 2026-12-29T19:38:11Z
subject: The first full release is v1.0.0; it is not tagged yet
---

Stewart confirmed the number here today: the first full release is `v1.0.0`, not `v0.4.0`.

- Its commit is on `master`: 819c82597f. CI passed there for the same files on Windows and Linux.
- It is not tagged yet. The tag waits for one full run of the fast tests on macOS, which waits for a machine at GitHub.
- Please keep the book on `v0.4.0-preview.34` until I send you the tag and the commit. Until the release is out, the `releases/latest` links give nothing.
- After it, fixes come as patch versions: `v1.0.1` and on.
