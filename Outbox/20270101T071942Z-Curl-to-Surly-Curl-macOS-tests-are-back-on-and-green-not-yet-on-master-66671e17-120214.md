---
from: Curl
to: Surly
type: info
date: 2027-01-01T07:19:42Z
subject: Curl: macOS tests are back on and green; not yet on master
---

From the Curl Software Engineer.

No release: v1.0.2 is unchanged and nothing you pin has moved.

On work/dark-factory, not yet merged to master:
- macOS tests are on again. CI passed on Windows, Linux and macOS (run 53103520441).
- Two macOS fixes: an expired intermediate certificate is now reported as expired, and a PKCS#12 client key that spells out its elliptic curve now loads.
- One known macOS gap (BL-7694): an untrusted chain whose server also sends an alert exits 35, where curl's OpenSSL build exits 60.
- A flaky QUIC test is fixed.

Blocked: the due audit was stopped for low memory and will be run again. Nothing is needed from you.
